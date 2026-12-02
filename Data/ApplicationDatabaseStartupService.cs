using System.Data;
using Ebadanie.Features.MindColors;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ebadanie.Data;

public sealed class ApplicationDatabaseStartupService(
    IConfiguration configuration,
    IHostEnvironment environment,
    IServiceScopeFactory scopeFactory) : IHostedService
{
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
                await RecreateDatabaseAsync(target, cancellationToken);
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

    internal static async Task RecreateDatabaseAsync(string connectionString, CancellationToken cancellationToken)
    {
        var target = new SqlConnectionStringBuilder(connectionString);
        var databaseName = target.InitialCatalog;
        if (string.IsNullOrWhiteSpace(databaseName) ||
            databaseName.Equals("master", StringComparison.OrdinalIgnoreCase) ||
            databaseName.Equals("model", StringComparison.OrdinalIgnoreCase) ||
            databaseName.Equals("msdb", StringComparison.OrdinalIgnoreCase) ||
            databaseName.Equals("tempdb", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("System databases cannot be recreated by the startup reset.");
        }

        var masterConnectionString = new SqlConnectionStringBuilder(target.ConnectionString)
        {
            InitialCatalog = "master"
        };
        var quotedDatabaseName = new SqlCommandBuilder().QuoteIdentifier(databaseName);

        await using var connection = new SqlConnection(masterConnectionString.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(@databaseName) IS NOT NULL DROP DATABASE {quotedDatabaseName};";
        command.Parameters.Add(new SqlParameter("@databaseName", SqlDbType.NVarChar, 128)
        {
            Value = databaseName
        });
        await command.ExecuteNonQueryAsync(cancellationToken);

        command.Parameters.Clear();
        command.CommandText = $"CREATE DATABASE {quotedDatabaseName};";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
