#nullable enable
using System.Security.Claims;
using Ebadanie.Features.Account;
using Microsoft.Extensions.Hosting;

namespace Ebadanie.Features.MindColors;

public static class SurveyDevelopmentActions
{
    public static bool IsAvailable(
        IHostEnvironment environment, ClaimsPrincipal? user, IConfiguration configuration, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsDevelopment() || EntraAuthentication.IsSessionActive(user, configuration, now);
    }

    public static bool ConfirmAllRows(
        IHostEnvironment environment,
        ClaimsPrincipal? user,
        IConfiguration configuration,
        DateTimeOffset now,
        SurveySession session,
        IEnumerable<(string RowId, IReadOnlyList<string> RankedTraitIds)> rowRankings)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rowRankings);
        if (!IsAvailable(environment, user, configuration, now))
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

    public static bool GenerateRandomAnswers(
        IHostEnvironment environment, ClaimsPrincipal? user, IConfiguration configuration,
        DateTimeOffset now, SurveyFlowState flow, Random random)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(random);
        if (!IsAvailable(environment, user, configuration, now))
        {
            return false;
        }

        var randomized = SurveyRandomizer.Apply(flow.Definition, enabled: true, random);
        var rankings = randomized.Rows.Select(row =>
            (RowId: row.Id, TraitIds: row.Traits.Select(trait => trait.Id).ToArray())).ToArray();

        // Avoid repeating the entire previous survey if the shuffle happens to match it.
        if (rankings.All(ranking =>
                flow.Session.GetAnswer(ranking.RowId).RankedTraitIds.SequenceEqual(ranking.TraitIds)))
        {
            var traits = rankings[0].TraitIds;
            (traits[0], traits[1]) = (traits[1], traits[0]);
        }

        flow.ForgetSavedReport();
        return ConfirmAllRows(environment, user, configuration, now, flow.Session,
            rankings.Select(ranking => (ranking.RowId, (IReadOnlyList<string>)ranking.TraitIds)));
    }
}
