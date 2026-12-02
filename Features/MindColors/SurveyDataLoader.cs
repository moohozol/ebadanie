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

    public static SurveyDefinition Load(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var document = JsonSerializer.Deserialize<SurveyPageDocument>(stream, JsonOptions)
            ?? throw new InvalidDataException($"MindColors JSON file '{filePath}' is empty.");
        return CreateDefinition(document, filePath);
    }

    private static SurveyDefinition CreateDefinition(SurveyPageDocument document, string filePath)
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

        if (document.Rows is null ||
            document.Rows.Any(row => row is null || row.Traits is null || row.Traits.Any(trait => trait is null)) ||
            document.Colors is null ||
            document.Colors.Any(color => color is null) ||
            document.RecommendationDescriptions is null ||
            document.RecommendationDescriptions.Values.Any(weights => weights is null) ||
            document.PageTexts is null)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' is missing required content collections.");
        }

        var definition = new SurveyDefinition(
            language,
            Array.AsReadOnly(document.Rows.Select(row => new SurveyRow(
                row.Id,
                Array.AsReadOnly(row.Traits.Select(trait => new SurveyTrait(trait.Id, trait.Color, trait.Text)).ToArray())
            )).ToArray()))
        {
            ShuffleOrder = document.ShuffleOrder,
            RecommendationDescriptions = new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(
                document.RecommendationDescriptions.ToDictionary(
                    entry => entry.Key,
                    entry => (IReadOnlyDictionary<string, string>)new ReadOnlyDictionary<string, string>(
                        new Dictionary<string, string>(entry.Value, StringComparer.Ordinal)),
                    StringComparer.Ordinal)),
            PageTexts = new ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(document.PageTexts, StringComparer.Ordinal))
        };

        var colorNames = new Dictionary<SurveyColor, string>();
        var introductionStories = new Dictionary<SurveyColor, string>();
        foreach (var color in document.Colors)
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
        }

        if (colorNames.Count != Enum.GetValues<SurveyColor>().Length)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must define each supported color exactly once.");
        }

        if (document.BookReference is null ||
            string.IsNullOrWhiteSpace(document.BookReference.Inspiration) ||
            string.IsNullOrWhiteSpace(document.BookReference.AuthorYear) ||
            string.IsNullOrWhiteSpace(document.BookReference.Title) ||
            string.IsNullOrWhiteSpace(document.BookReference.Publication) ||
            !Uri.TryCreate(document.BookReference.Url, UriKind.Absolute, out var bookUrl) ||
            bookUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' has an invalid book reference.");
        }

        var traitIds = definition.Rows.SelectMany(row => row.Traits).Select(trait => trait.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (!traitIds.SetEquals(definition.RecommendationDescriptions.Keys) ||
            definition.RecommendationDescriptions.Values.Any(weights =>
                weights is null ||
                weights.Count != 2 ||
                !weights.TryGetValue("3", out var three) || string.IsNullOrWhiteSpace(three) ||
                !weights.TryGetValue("4", out var four) || string.IsNullOrWhiteSpace(four)))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must provide descriptions for every trait and weight.");
        }

        if (definition.PageTexts.Count == 0 ||
            definition.PageTexts.Any(text => string.IsNullOrWhiteSpace(text.Key) || string.IsNullOrWhiteSpace(text.Value)))
        {
            throw new InvalidDataException($"MindColors JSON file '{filePath}' must provide non-empty page translations.");
        }

        definition = definition with
        {
            ColorNames = new ReadOnlyDictionary<SurveyColor, string>(colorNames),
            ColorIntroductionStories = new ReadOnlyDictionary<SurveyColor, string>(introductionStories),
            BookReference = new SurveyBookReference(
                document.BookReference.Inspiration,
                document.BookReference.AuthorYear,
                document.BookReference.Title,
                document.BookReference.Publication,
                document.BookReference.Url)
        };

        SurveyDefinitionValidator.Validate(definition);
        return definition;
    }

    public static string GetDataFilePath(string dataDirectory, string cultureName)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        return Path.Combine(dataDirectory, $"mindcolors.{language}.json");
    }

    private sealed class SurveyPageDocument
    {
        public string Language { get; init; } = "";
        public bool ShuffleOrder { get; init; }
        public List<SurveyRowDocument> Rows { get; init; } = [];
        public Dictionary<string, Dictionary<string, string>> RecommendationDescriptions { get; init; } =
            new(StringComparer.Ordinal);
        public List<ColorDocument> Colors { get; init; } = [];
        public BookReferenceDocument? BookReference { get; init; }
        public Dictionary<string, string> PageTexts { get; init; } = new(StringComparer.Ordinal);
    }

    private sealed class SurveyRowDocument
    {
        public string Id { get; init; } = "";
        public List<SurveyTraitDocument> Traits { get; init; } = [];
    }

    private sealed class SurveyTraitDocument
    {
        public string Id { get; init; } = "";
        public SurveyColor Color { get; init; }
        public string Text { get; init; } = "";
    }

    private sealed class ColorDocument
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string IntroductionStory { get; init; } = "";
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
