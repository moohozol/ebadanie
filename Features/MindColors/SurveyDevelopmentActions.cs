using Microsoft.Extensions.Hosting;

namespace MindColors.Features.MindColors;

public static class SurveyDevelopmentActions
{
    public static bool IsAvailable(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsDevelopment();
    }

    public static bool ConfirmAllRows(
        IHostEnvironment environment,
        SurveySession session,
        IEnumerable<(string RowId, IReadOnlyList<string> RankedTraitIds)> rowRankings)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rowRankings);
        if (!IsAvailable(environment))
        {
            return false;
        }

        foreach (var (rowId, rankedTraitIds) in rowRankings)
        {
            session.SetRanking(rowId, rankedTraitIds);
            session.ConfirmRow(rowId);
        }

        return true;
    }
}
