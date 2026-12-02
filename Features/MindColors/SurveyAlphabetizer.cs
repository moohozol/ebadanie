using System.Globalization;

namespace Ebadanie.Features.MindColors;

public static class SurveyAlphabetizer
{
    public static SurveyDefinition Apply(
        SurveyDefinition definition,
        IReadOnlyDictionary<string, string> traitTexts,
        string cultureName)
    {
        SurveyDefinitionValidator.Validate(definition);
        ArgumentNullException.ThrowIfNull(traitTexts);
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);

        var comparer = StringComparer.Create(CultureInfo.GetCultureInfo(cultureName), ignoreCase: true);
        var rows = definition.Rows
            .Select(row => row with
            {
                Traits = row.Traits
                    .OrderBy(trait => traitTexts[trait.Id], comparer)
                    .ThenBy(trait => trait.Id, StringComparer.Ordinal)
                    .ToArray()
            })
            .ToArray();

        return definition with { Rows = rows };
    }
}
