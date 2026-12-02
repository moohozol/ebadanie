namespace Ebadanie.Features.MindColors;

public static class SurveyDefinitionValidator
{
    private static readonly SurveyColor[] ExpectedColors = Enum.GetValues<SurveyColor>();

    public static void Validate(SurveyDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.Rows.Count != 15)
        {
            throw new InvalidDataException("A survey definition must contain exactly 15 rows.");
        }

        if (definition.Rows.Any(row => row is null) ||
            definition.Rows.Select(row => row.Id).Any(string.IsNullOrWhiteSpace) ||
            definition.Rows.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != definition.Rows.Count)
        {
            throw new InvalidDataException("Survey row IDs must be non-empty and unique.");
        }

        var traits = definition.Rows.SelectMany(row => row.Traits).ToArray();
        if (traits.Any(trait => trait is null || string.IsNullOrWhiteSpace(trait.Id)) ||
            traits.Select(trait => trait.Id).Distinct(StringComparer.Ordinal).Count() != traits.Length)
        {
            throw new InvalidDataException("Survey trait IDs and text must be non-empty, and trait IDs must be unique.");
        }

        foreach (var row in definition.Rows)
        {
            if (row.Traits.Count != ExpectedColors.Length ||
                !row.Traits.Select(trait => trait.Color).Order().SequenceEqual(ExpectedColors.Order()))
            {
                throw new InvalidDataException($"Survey row '{row.Id}' must contain exactly one trait of each color.");
            }
        }
    }
}
