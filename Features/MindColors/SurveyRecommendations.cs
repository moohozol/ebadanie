using System.Globalization;

namespace Ebadanie.Features.MindColors;

public sealed record SurveyRecommendationTrait(string Text, string Description);

public sealed record SurveyRecommendation(
    SurveyColor Color,
    int Weight,
    IReadOnlyList<SurveyRecommendationTrait> Traits);

public static class SurveyRecommendations
{
    public static IReadOnlyList<SurveyRecommendation> Localize(
        IReadOnlyList<SurveyRecommendationSelection> selections,
        SurveyDefinition definition,
        MindColorsPageContent content)
    {
        ArgumentNullException.ThrowIfNull(selections);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(content);

        var traitsById = definition.Rows.SelectMany(row => row.Traits)
            .ToDictionary(trait => trait.Id, StringComparer.Ordinal);
        return selections.Select(selection =>
        {
            var traits = selection.TraitIds.Select(traitId =>
            {
                if (traitsById[traitId].Color != selection.Color)
                {
                    throw new InvalidDataException($"Selected trait '{traitId}' does not belong to '{selection.Color}'.");
                }

                return new SurveyRecommendationTrait(
                    content.TraitTexts[traitId],
                    content.RecommendationDescriptions[traitId][selection.Weight.ToString(CultureInfo.InvariantCulture)]);
            })
                .ToArray();
            return new SurveyRecommendation(selection.Color, selection.Weight, traits);
        }).ToArray();
    }
}
