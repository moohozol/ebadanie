using System.Globalization;

namespace Ebadanie.Features.MindColors;

public sealed record SurveyRecommendationTrait(string Text, string Description);

public sealed record SurveyRecommendation(
    SurveyColor Color,
    int Weight,
    IReadOnlyList<SurveyRecommendationTrait> Traits);

public static class SurveyRecommendations
{
    public static IReadOnlyList<SurveyRecommendation> Create(
        SurveyFlowState flow, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> descriptions)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(descriptions);
        var result = flow.Result ?? throw new InvalidOperationException("The survey must be completed before creating recommendations.");
        var highScores = result.Scores.Where(score => SurveyScoring.GetLevel(score.Percentage) == SurveyScoreLevel.High).ToArray();
        var selected = highScores.Length > 0
            ? highScores
            : result.Scores.Where(score => score.Points == result.Scores[0].Points).ToArray();

        var weightedTraits = flow.Definition.Rows.SelectMany(row =>
        {
            var answer = flow.Session.GetAnswer(row.Id);
            var byId = row.Traits.ToDictionary(trait => trait.Id, StringComparer.Ordinal);
            return answer.RankedTraitIds.Select((id, index) => (Trait: byId[id], Weight: 4 - index));
        }).ToArray();

        return selected.Select(score =>
        {
            var traits = weightedTraits.Where(item => item.Trait.Color == score.Color).ToArray();
            var weight = traits.Any(item => item.Weight == 4) ? 4 : 3;
            var recommendations = traits.Where(item => item.Weight == weight)
                .Select(item => new SurveyRecommendationTrait(item.Trait.Text, descriptions[item.Trait.Id][weight.ToString(CultureInfo.InvariantCulture)]))
                .ToArray();
            if (recommendations.Length == 0)
            {
                throw new InvalidOperationException($"Recommended color '{score.Color}' has no traits ranked 4 or 3.");
            }

            return new SurveyRecommendation(score.Color, weight, recommendations);
        }).ToArray();
    }
}
