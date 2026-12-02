using Ebadanie.Data;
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
        var connectionString = SqlServerTestDatabase.CreateConnectionString(databaseName);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApplicationDatabaseStartupService.RecreateDatabaseAsync(connectionString, CancellationToken.None));
    }

    [Fact]
    public async Task RecreateDropsOnlyTheRequestedDatabase()
    {
        await using var target = await SqlServerTestDatabase.CreateAsync();
        await using var sentinel = await SqlServerTestDatabase.CreateAsync();
        await target.ExecuteAsync("CREATE TABLE dbo.PreservedData (Id int NOT NULL);");
        await sentinel.ExecuteAsync("CREATE TABLE dbo.PreservedData (Id int NOT NULL);");

        await ApplicationDatabaseStartupService.RecreateDatabaseAsync(
            target.ConnectionString,
            CancellationToken.None);

        Assert.False(await target.TableExistsAsync("dbo", "PreservedData"));
        Assert.True(await sentinel.TableExistsAsync("dbo", "PreservedData"));
    }
}
