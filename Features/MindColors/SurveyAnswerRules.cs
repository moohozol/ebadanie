namespace Ebadanie.Features.MindColors;

public static class SurveyAnswerRules
{
    private static readonly int[] RankPoints = [4, 3, 2, 1];

    public static int GetPointsForRank(int zeroBasedRank)
    {
        if ((uint)zeroBasedRank >= RankPoints.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(zeroBasedRank));
        }

        return RankPoints[zeroBasedRank];
    }

    public static bool IsValidRanking(SurveyRow row, IReadOnlyList<string> rankedTraitIds)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(rankedTraitIds);

        var expectedIds = row.Traits.Select(trait => trait.Id).ToHashSet(StringComparer.Ordinal);
        return rankedTraitIds.Count == expectedIds.Count &&
            rankedTraitIds.Distinct(StringComparer.Ordinal).Count() == expectedIds.Count &&
            rankedTraitIds.ToHashSet(StringComparer.Ordinal).SetEquals(expectedIds);
    }

    public static void ValidateConfirmedAnswer(SurveyRow row, SurveyRowAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(answer);

        if (!answer.IsConfirmed)
        {
            throw new InvalidOperationException($"Survey row '{row.Id}' has not been confirmed.");
        }

        if (!IsValidRanking(row, answer.RankedTraitIds))
        {
            throw new InvalidOperationException($"Survey row '{row.Id}' must rank each of its four traits exactly once.");
        }
    }
}
