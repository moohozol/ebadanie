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

public sealed record SurveyTrait(string Id, SurveyColor Color);

public sealed record SurveyRow(string Id, IReadOnlyList<SurveyTrait> Traits);

public sealed record SurveyDefinition(IReadOnlyList<SurveyRow> Rows);

public sealed record SurveyBookReference(
    string Inspiration,
    string AuthorYear,
    string Title,
    string Publication,
    string Url);

public sealed record SurveyReportReflection(
    string Title,
    IReadOnlyList<string> Paragraphs,
    string ColorPromptsTitle);

public sealed record MindColorsPageContent(
    string Language,
    SurveyDefinition Definition,
    bool ShuffleOrder,
    IReadOnlyDictionary<string, string> TraitTexts,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RecommendationDescriptions,
    IReadOnlyDictionary<SurveyColor, string> ColorNames,
    IReadOnlyDictionary<SurveyColor, string> ColorIntroductionStories,
    IReadOnlyDictionary<SurveyColor, IReadOnlyList<string>> ColorReflectionPrompts,
    SurveyReportReflection? ReportReflection,
    SurveyBookReference BookReference,
    IReadOnlyDictionary<string, string> PageTexts);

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
