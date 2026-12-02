using System.Data;
using Ebadanie.Data;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Ebadanie.Tests;

public sealed class DatabaseRecreationTests
{
    [Theory]
    [InlineData("master")]
    [InlineData("model")]
    [InlineData("msdb")]
    [InlineData("tempdb")]
    public async Task RecreateRejectsSystemDatabases(string databaseName)
    {
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName,
            IntegratedSecurity = true
        }.ConnectionString;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApplicationDatabaseStartupService.RecreateDatabaseAsync(connectionString, CancellationToken.None));
    }

    [Fact]
    public async Task RecreateDropsOnlyTheRequestedDatabase()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var targetName = $"EbadanieResetProbe_{Guid.NewGuid():N}";
        var sentinelName = $"EbadanieResetSentinel_{Guid.NewGuid():N}";
        var targetConnectionString = CreateConnectionString(targetName);
        var masterConnectionString = CreateConnectionString("master");

        try
        {
            await CreateDatabaseAsync(masterConnectionString, targetName);
            await CreateDatabaseAsync(masterConnectionString, sentinelName);
            await ExecuteAsync(targetConnectionString, "CREATE TABLE dbo.PreservedData (Id int NOT NULL);");
            await ExecuteAsync(CreateConnectionString(sentinelName), "CREATE TABLE dbo.PreservedData (Id int NOT NULL);");

            await ApplicationDatabaseStartupService.RecreateDatabaseAsync(
                targetConnectionString,
                CancellationToken.None);

            Assert.False(await TableExistsAsync(targetConnectionString));
            Assert.True(await TableExistsAsync(CreateConnectionString(sentinelName)));
        }
        finally
        {
            await DropDatabaseAsync(masterConnectionString, targetName);
            await DropDatabaseAsync(masterConnectionString, sentinelName);
        }
    }

    private static string CreateConnectionString(string databaseName) =>
        new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = false
        }.ConnectionString;

    private static async Task CreateDatabaseAsync(string connectionString, string databaseName)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE {new SqlCommandBuilder().QuoteIdentifier(databaseName)};";
        await command.ExecuteNonQueryAsync();
    }

    private static async Task DropDatabaseAsync(string connectionString, string databaseName)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(@databaseName) IS NOT NULL DROP DATABASE {new SqlCommandBuilder().QuoteIdentifier(databaseName)};";
        command.Parameters.Add(new SqlParameter("@databaseName", SqlDbType.NVarChar, 128)
        {
            Value = databaseName
        });
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<bool> TableExistsAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT IIF(OBJECT_ID(N'dbo.PreservedData', N'U') IS NULL, 0, 1);";
        return (int)(await command.ExecuteScalarAsync())! == 1;
    }
}
