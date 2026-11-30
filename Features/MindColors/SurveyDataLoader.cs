using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MindColors.Features.MindColors;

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
        var document = JsonSerializer.Deserialize<SurveyDataDocument>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Survey data file '{filePath}' is empty.");

        var definition = new SurveyDefinition(
            document.Language,
            document.Rows.Select(row => new SurveyRow(
                row.Id,
                row.Traits.Select(trait => new SurveyTrait(trait.Id, trait.Color, trait.Text)).ToArray()
            )).ToArray());

        SurveyDefinitionValidator.Validate(definition);
        return definition;
    }

    public static string GetDataFilePath(string dataDirectory, string cultureName)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        if (language is not ("pl" or "en" or "uk"))
        {
            throw new NotSupportedException($"Survey translations are not available for '{language}'.");
        }

        return Path.Combine(dataDirectory, $"survey.{language}.json");
    }

    private sealed class SurveyDataDocument
    {
        public string Language { get; init; } = "";
        public List<SurveyRowDocument> Rows { get; init; } = [];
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
}
