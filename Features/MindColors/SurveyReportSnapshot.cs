namespace MindColors.Features.MindColors;

public sealed record SurveyReportSnapshot(
    string Language,
    IReadOnlyList<SurveyRowAnswer> Answers,
    SurveyResult Result,
    IReadOnlyDictionary<SurveyColor, SurveyScoreLevel> Levels,
    IReadOnlyList<SurveyRecommendation> Recommendations)
{
    public static SurveyReportSnapshot Create(
        SurveyFlowState flow,
        IReadOnlyDictionary<string, Dictionary<string, string>> descriptions)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(descriptions);

        var result = flow.Result
            ?? throw new InvalidOperationException("The survey must be completed before creating a report.");
        var answers = flow.Definition.Rows.Select(row =>
        {
            var answer = flow.Session.GetAnswer(row.Id);
            return answer with { RankedTraitIds = answer.RankedTraitIds.ToArray() };
        }).ToArray();

        return new SurveyReportSnapshot(
            flow.Definition.Language,
            answers,
            new SurveyResult(result.Scores.ToArray(), result.DominantColor),
            result.Scores.ToDictionary(score => score.Color, score => SurveyScoring.GetLevel(score.Percentage)),
            SurveyRecommendations.Create(flow, descriptions).ToArray());
    }
}
