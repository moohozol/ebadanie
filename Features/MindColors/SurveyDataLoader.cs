#nullable enable

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ebadanie.Features.MindColors;

public static class SurveyDataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static MindColorsPageContent Load(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var document = JsonSerializer.Deserialize<SurveyPageDocument>(stream, JsonOptions)
            ?? throw new InvalidDataException($"MindColors JSON file '{filePath}' is empty.");
        return CreatePageContent(document, filePath);
    }

    private static MindColorsPageContent CreatePageContent(SurveyPageDocument document, string filePath)
    {
        if (string.IsNullOrWhiteSpace(document.Language))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' has no language code.");
        }

        var language = CultureInfo.GetCultureInfo(document.Language).TwoLetterISOLanguageName;
        if (!string.Equals(language, document.Language, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must use the normalized language code '{language}'.");
        }

        var definitionDocument = document.Definition;
        var contentDocument = document.Content;
        if (document.Settings is null ||
            definitionDocument?.Rows is null ||
            definitionDocument.Rows.Any(row => row is null || row.Traits is null || row.Traits.Any(trait => trait is null)) ||
            contentDocument?.TraitTexts is null ||
            contentDocument.RecommendationDescriptions is null ||
            contentDocument.RecommendationDescriptions.Values.Any(weights => weights is null) ||
            contentDocument.Colors is null ||
            contentDocument.Colors.Any(color => color is null) ||
            contentDocument.PageTexts is null)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' is missing required content collections.");
        }

        var definition = new SurveyDefinition(
            Array.AsReadOnly(definitionDocument.Rows.Select(row => new SurveyRow(
                row.Id,
                Array.AsReadOnly(row.Traits!.Select(trait => new SurveyTrait(trait.Id, trait.Color)).ToArray())
            )).ToArray()));
        var traitIds = definition.Rows.SelectMany(row => row.Traits).Select(trait => trait.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (!traitIds.SetEquals(contentDocument.TraitTexts.Keys) ||
            contentDocument.TraitTexts.Values.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must provide text for every survey trait.");
        }

        var recommendationDescriptions = new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(
            contentDocument.RecommendationDescriptions.ToDictionary(
                entry => entry.Key,
                entry => (IReadOnlyDictionary<string, string>)new ReadOnlyDictionary<string, string>(
                    new Dictionary<string, string>(entry.Value, StringComparer.Ordinal)),
                StringComparer.Ordinal));
        if (!traitIds.SetEquals(recommendationDescriptions.Keys) ||
            recommendationDescriptions.Values.Any(weights =>
                weights.Count != 2 ||
                !weights.TryGetValue("3", out var three) || string.IsNullOrWhiteSpace(three) ||
                !weights.TryGetValue("4", out var four) || string.IsNullOrWhiteSpace(four)))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must provide descriptions for every trait and weight.");
        }

        var colorNames = new Dictionary<SurveyColor, string>();
        var introductionStories = new Dictionary<SurveyColor, string>();
        var colorReflectionPrompts = new Dictionary<SurveyColor, IReadOnlyList<string>>();
        foreach (var color in contentDocument.Colors)
        {
            if (!Enum.TryParse<SurveyColor>(color.Id, ignoreCase: false, out var parsedColor) ||
                !Enum.IsDefined(parsedColor) ||
                string.IsNullOrWhiteSpace(color.Name) ||
                string.IsNullOrWhiteSpace(color.IntroductionStory) ||
                !colorNames.TryAdd(parsedColor, color.Name) ||
                !introductionStories.TryAdd(parsedColor, color.IntroductionStory))
            {
                throw new InvalidDataException($"MindColors JSON file '{filePath}' has an invalid color entry '{color.Id}'.");
            }

            if (color.ReflectionPrompts is { Count: > 0 })
            {
                if (color.ReflectionPrompts.Any(string.IsNullOrWhiteSpace))
                {
                    throw new InvalidDataException(
                        $"MindColors JSON file '{filePath}' has an invalid reflection prompt for color '{color.Id}'.");
                }

                colorReflectionPrompts.Add(parsedColor,
                    Array.AsReadOnly(color.ReflectionPrompts.ToArray()));
            }
        }

        if (colorNames.Count != Enum.GetValues<SurveyColor>().Length)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must define each supported color exactly once.");
        }

        var reflectionDocument = contentDocument.Reflection;
        SurveyReportReflection? reportReflection = null;
        if (reflectionDocument is not null)
        {
            if (string.IsNullOrWhiteSpace(reflectionDocument.Title) ||
                reflectionDocument.Paragraphs is null ||
                reflectionDocument.Paragraphs.Count == 0 ||
                reflectionDocument.Paragraphs.Any(string.IsNullOrWhiteSpace) ||
                string.IsNullOrWhiteSpace(reflectionDocument.ColorPromptsTitle))
            {
                throw new InvalidDataException(
                    $"MindColors JSON file '{filePath}' has invalid report reflection content.");
            }

            reportReflection = new SurveyReportReflection(
                reflectionDocument.Title,
                Array.AsReadOnly(reflectionDocument.Paragraphs.ToArray()),
                reflectionDocument.ColorPromptsTitle);
        }

        if (colorReflectionPrompts.Count != 0 &&
            (colorReflectionPrompts.Count != colorNames.Count || reportReflection is null))
        {
            throw new InvalidDataException(
                $"MindColors JSON file '{filePath}' must provide reflection prompts and report content for every color.");
        }

        var bookReference = contentDocument.BookReference;
        if (bookReference is null ||
            string.IsNullOrWhiteSpace(bookReference.Inspiration) ||
            string.IsNullOrWhiteSpace(bookReference.AuthorYear) ||
            string.IsNullOrWhiteSpace(bookReference.Title) ||
            string.IsNullOrWhiteSpace(bookReference.Publication) ||
            !Uri.TryCreate(bookReference.Url, UriKind.Absolute, out var bookUrl) ||
            bookUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' has an invalid book reference.");
        }

        var pageTexts = new ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(contentDocument.PageTexts, StringComparer.Ordinal));
        if (pageTexts.Count == 0 ||
            pageTexts.Any(text => string.IsNullOrWhiteSpace(text.Key) || string.IsNullOrWhiteSpace(text.Value)))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must provide non-empty page translations.");
        }

        SurveyDefinitionValidator.Validate(definition);
        return new MindColorsPageContent(
            language,
            definition,
            document.Settings.ShuffleOrder,
            new ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(contentDocument.TraitTexts, StringComparer.Ordinal)),
            recommendationDescriptions,
            new ReadOnlyDictionary<SurveyColor, string>(colorNames),
            new ReadOnlyDictionary<SurveyColor, string>(introductionStories),
            new ReadOnlyDictionary<SurveyColor, IReadOnlyList<string>>(colorReflectionPrompts),
            reportReflection,
            new SurveyBookReference(
                bookReference.Inspiration,
                bookReference.AuthorYear,
                bookReference.Title,
                bookReference.Publication,
                bookReference.Url),
            pageTexts);
    }

    public static string GetDataFilePath(string dataDirectory, string cultureName)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        return Path.Combine(dataDirectory, $"mindcolors.{language}.json");
    }

    private sealed class SurveyPageDocument
    {
        public string Language { get; init; } = "";
        public SurveyPageSettingsDocument? Settings { get; init; }
        public SurveyDefinitionDocument? Definition { get; init; }
        public SurveyPageContentDocument? Content { get; init; }
    }

    private sealed class SurveyPageSettingsDocument
    {
        public bool ShuffleOrder { get; init; }
    }

    private sealed class SurveyDefinitionDocument
    {
        public List<SurveyRowDocument>? Rows { get; init; }
    }

    private sealed class SurveyPageContentDocument
    {
        public Dictionary<string, string>? TraitTexts { get; init; }
        public Dictionary<string, Dictionary<string, string>>? RecommendationDescriptions { get; init; }
        public List<ColorDocument>? Colors { get; init; }
        public SurveyReportReflectionDocument? Reflection { get; init; }
        public BookReferenceDocument? BookReference { get; init; }
        public Dictionary<string, string>? PageTexts { get; init; }
    }

    private sealed class SurveyRowDocument
    {
        public string Id { get; init; } = "";
        public List<SurveyTraitDocument>? Traits { get; init; }
    }

    private sealed class SurveyTraitDocument
    {
        public string Id { get; init; } = "";
        public SurveyColor Color { get; init; }
    }

    private sealed class ColorDocument
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string IntroductionStory { get; init; } = "";
        public List<string>? ReflectionPrompts { get; init; }
    }

    private sealed class SurveyReportReflectionDocument
    {
        public string Title { get; init; } = "";
        public List<string>? Paragraphs { get; init; }
        public string ColorPromptsTitle { get; init; } = "";
    }

    private sealed class BookReferenceDocument
    {
        public string Inspiration { get; init; } = "";
        public string AuthorYear { get; init; } = "";
        public string Title { get; init; } = "";
        public string Publication { get; init; } = "";
        public string Url { get; init; } = "";
    }
}
