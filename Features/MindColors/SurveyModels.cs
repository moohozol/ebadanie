#nullable enable

namespace Ebadanie.Features.MindColors;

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

public sealed record SurveyBookReference(
    string Inspiration,
    string AuthorYear,
    string Title,
    string Publication,
    string Url);

public sealed record SurveyDefinition(string Language, IReadOnlyList<SurveyRow> Rows)
{
    public bool ShuffleOrder { get; init; }

    public IReadOnlyDictionary<SurveyColor, string> ColorNames { get; init; } =
        new Dictionary<SurveyColor, string>();

    public IReadOnlyDictionary<SurveyColor, string> ColorIntroductionStories { get; init; } =
        new Dictionary<SurveyColor, string>();

    public SurveyBookReference? BookReference { get; init; }

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RecommendationDescriptions { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> PageTexts { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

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
