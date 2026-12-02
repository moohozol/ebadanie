namespace Ebadanie.Features.MindColors;

public sealed record SurveyRecommendationSelection(
    SurveyColor Color,
    int Weight,
    IReadOnlyList<string> TraitIds);

public static class SurveyRecommendationSelector
{
    public static IReadOnlyList<SurveyRecommendationSelection> Select(SurveyFlowState flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        var result = flow.Result
            ?? throw new InvalidOperationException("The survey must be completed before selecting recommendations.");
        var highScores = result.Scores
            .Where(score => SurveyScoring.GetLevel(score.Percentage) == SurveyScoreLevel.High)
            .ToArray();
        var selected = highScores.Length > 0
            ? highScores
            : result.Scores.Where(score => score.Points == result.Scores[0].Points).ToArray();

        var weightedTraits = flow.Definition.Rows.SelectMany(row =>
        {
            var answer = flow.Session.GetAnswer(row.Id);
            var traitsById = row.Traits.ToDictionary(trait => trait.Id, StringComparer.Ordinal);
            return answer.RankedTraitIds.Select((id, index) =>
                (Trait: traitsById[id], Weight: SurveyAnswerRules.GetPointsForRank(index)));
        }).ToArray();

        return selected.Select(score =>
        {
            var colorTraits = weightedTraits.Where(item => item.Trait.Color == score.Color).ToArray();
            var weight = colorTraits.Any(item => item.Weight == 4) ? 4 : 3;
            var traitIds = colorTraits.Where(item => item.Weight == weight)
                .Select(item => item.Trait.Id)
                .ToArray();
            if (traitIds.Length == 0)
            {
                throw new InvalidOperationException($"Recommended color '{score.Color}' has no traits ranked 4 or 3.");
            }

            return new SurveyRecommendationSelection(score.Color, weight, Array.AsReadOnly(traitIds));
        }).ToArray();
    }
}
