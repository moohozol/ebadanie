using Ebadanie.Features.MindColors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Data.SqlClient;

namespace Ebadanie.Data;

public sealed class ApplicationDatabaseStartupService(
    IConfiguration configuration,
    IHostEnvironment environment,
    IServiceScopeFactory scopeFactory) : IHostedService
{
    private const string ResetTablesCommand = """
        IF OBJECT_ID(N'[dbo].[AspNetUserTokens]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetUserTokens];
        IF OBJECT_ID(N'[dbo].[AspNetUserLogins]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetUserLogins];
        IF OBJECT_ID(N'[dbo].[AspNetUserClaims]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetUserClaims];
        IF OBJECT_ID(N'[dbo].[AspNetUserRoles]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetUserRoles];
        IF OBJECT_ID(N'[dbo].[AspNetRoleClaims]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetRoleClaims];
        IF OBJECT_ID(N'[dbo].[AspNetUsers]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetUsers];
        IF OBJECT_ID(N'[dbo].[AspNetRoles]', N'U') IS NOT NULL DROP TABLE [dbo].[AspNetRoles];
        IF OBJECT_ID(N'[dbo].[Reports]', N'U') IS NOT NULL DROP TABLE [dbo].[Reports];
        IF OBJECT_ID(N'[MindColors].[Reports]', N'U') IS NOT NULL DROP TABLE [MindColors].[Reports];
        IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL DROP TABLE [dbo].[__EFMigrationsHistory];
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var reset = configuration.GetValue<bool>("Database:ResetOnStartup");
        var autoMigrate = configuration.GetValue<bool>("Database:AutoMigrate");
        if (!reset && !autoMigrate)
        {
            return;
        }

        if (reset)
        {
            var identityConnection = configuration.GetConnectionString("MindColorsConnection")
                ?? throw new InvalidOperationException("The Identity connection string must be configured.");
            var reportsConnection = configuration.GetConnectionString("Ebadanie")
                ?? throw new InvalidOperationException("The Ebadanie connection string must be configured.");
            var targets = TestDatabaseResetPolicy.ResolveTargets(
                environment.EnvironmentName,
                configuration["Database:Provider"] ?? "Sqlite",
                identityConnection,
                reportsConnection,
                configuration["Database:ResetTarget"] ?? "");

            foreach (var target in targets)
            {
                await ResetTablesAsync(target, cancellationToken);
            }
        }

        using var scope = scopeFactory.CreateScope();
        if (reset || autoMigrate)
        {
            var identity = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
            await identity.Database.MigrateAsync(cancellationToken);
        }

        if (reset)
        {
            var reportsFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ReportStorageContext>>();
            await using var reports = await reportsFactory.CreateDbContextAsync(cancellationToken);
            await reports.Database.MigrateAsync(cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task ResetTablesAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = ResetTablesCommand;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
