#nullable enable
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Ebadanie.Features.MindColors;

public sealed class PlanningRetentionService(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<PlanningRetentionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var contexts = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ReportStorageContext>>();
                await RemoveExpiredAsync(contexts, clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException or DbUpdateException)
            {
                logger.LogError(exception, "Could not remove expired MindColors planning records.");
            }
            if (!await timer.WaitForNextTickAsync(stoppingToken))
                return;
        }
    }

    internal static async Task RemoveExpiredAsync(
        IDbContextFactory<ReportStorageContext> contexts, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var cutoff = now.AddYears(-1).UtcTicks;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var expired = db.PlannedSurveys.Where(x => (x.CompletedTicks ?? x.CreatedTicks) <= cutoff);
        await db.Reports.Where(report => expired.Any(x => x.ReportId == report.Id))
            .ExecuteDeleteAsync(cancellationToken);
        await expired.ExecuteDeleteAsync(cancellationToken);
        await db.Reports.Where(report => report.ExpiresTicks <= now.UtcTicks)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
