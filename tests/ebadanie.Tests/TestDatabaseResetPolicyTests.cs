using Ebadanie.Data;
using Xunit;

namespace Ebadanie.Tests;

public sealed class TestDatabaseResetPolicyTests
{
    private const string LocalDbConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=EbadanieLocal;Integrated Security=true;TrustServerCertificate=true";
    private const string TestDbConnection =
        "Server=tcp:test-sql.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False";

    [Fact]
    public void DevelopmentResetAllowsOnlyTheTwoConfiguredLocalDbDatabases()
    {
        var targets = TestDatabaseResetPolicy.ResolveTargets(
            "Development",
            "SqlServer",
            LocalDbConnection,
            TestDatabaseResetPolicy.DevelopmentTarget);

        Assert.Equal([LocalDbConnection], targets);
    }

    [Fact]
    public void TestResetRequiresExplicitlyMatchingServerAndDatabase()
    {
        var targets = TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            TestDbConnection,
            "tcp:test-sql.database.windows.net,1433|ebadanie");

        Assert.Single(targets);
        Assert.Equal(TestDbConnection, targets[0]);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ResetIsRejectedOutsideDevelopmentAndTest(string environment)
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            environment,
            "SqlServer",
            TestDbConnection,
            "tcp:test-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void TestResetRejectsAConnectionToAnotherDatabase()
    {
        var otherDatabase = TestDbConnection.Replace("Database=ebadanie", "Database=shared", StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            otherDatabase,
            "tcp:test-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void TestResetRejectsAnUnconfirmedServerTarget()
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            TestDbConnection,
            "other-sql.database.windows.net|ebadanie"));
    }

    [Fact]
    public void ResetRejectsNonSqlServerProviders()
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Development",
            "PostgreSql",
            LocalDbConnection,
            TestDatabaseResetPolicy.DevelopmentTarget));
    }
}
