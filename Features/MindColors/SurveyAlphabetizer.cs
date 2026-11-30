using System.Globalization;

namespace MindColors.Features.MindColors;

public static class SurveyAlphabetizer
{
    public static SurveyDefinition Apply(SurveyDefinition definition)
    {
        SurveyDefinitionValidator.Validate(definition);

        var comparer = StringComparer.Create(CultureInfo.GetCultureInfo(definition.Language), ignoreCase: true);
        var rows = definition.Rows
            .Select(row => row with
            {
                Traits = row.Traits
                    .OrderBy(trait => trait.Text, comparer)
                    .ThenBy(trait => trait.Id, StringComparer.Ordinal)
                    .ToArray()
            })
            .ToArray();

        return definition with { Rows = rows };
    }
}
