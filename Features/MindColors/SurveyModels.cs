namespace MindColors.Features.MindColors;

public enum SurveyColor
{
    Red,
    Blue,
    Yellow,
    Green
}

public enum SurveyScoreLevel
{
    Low,
    Medium,
    High
}

public sealed record SurveyTrait(string Id, SurveyColor Color, string Text);

public sealed record SurveyRow(string Id, IReadOnlyList<SurveyTrait> Traits);

public sealed record SurveyDefinition(string Language, IReadOnlyList<SurveyRow> Rows);

public sealed record SurveyRowAnswer(
    string RowId,
    IReadOnlyList<string> RankedTraitIds,
    bool IsConfirmed);

public sealed record SurveyColorScore(
    SurveyColor Color,
    int Points,
    double Percentage,
    int Rank);

public sealed record SurveyResult(
    IReadOnlyList<SurveyColorScore> Scores,
    SurveyColor? DominantColor);
