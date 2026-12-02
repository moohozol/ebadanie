using Ebadanie.Data;
using Xunit;

namespace Ebadanie.Tests;

public sealed class TestDatabaseResetPolicyTests
{
    private const string IdentityLocalDb =
        @"Server=(localdb)\MSSQLLocalDB;Database=MindColorsLocal;Integrated Security=true;TrustServerCertificate=true";
    private const string ReportsLocalDb =
        @"Server=(localdb)\MSSQLLocalDB;Database=MindColorsReportsLocal;Integrated Security=true;TrustServerCertificate=true";
    private const string IdentityTestDb =
        "Server=tcp:test-sql.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False";
    private const string ReportsTestDb =
        "Server=tcp:test-sql.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False";

    [Fact]
    public void DevelopmentResetAllowsOnlyTheTwoConfiguredLocalDbDatabases()
    {
        var targets = TestDatabaseResetPolicy.ResolveTargets(
            "Development",
            "SqlServer",
            IdentityLocalDb,
            ReportsLocalDb,
            TestDatabaseResetPolicy.DevelopmentTarget);

        Assert.Equal([IdentityLocalDb, ReportsLocalDb], targets);
    }

    [Fact]
    public void TestResetRequiresExplicitlyMatchingServerAndDatabase()
    {
        var targets = TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            IdentityTestDb,
            ReportsTestDb,
            "tcp:test-sql.database.windows.net,1433|ebadanie");

        Assert.Single(targets);
        Assert.Equal(IdentityTestDb, targets[0]);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ResetIsRejectedOutsideDevelopmentAndTest(string environment)
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            environment,
            "SqlServer",
            IdentityTestDb,
            ReportsTestDb,
            "tcp:test-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void TestResetRejectsAConnectionToAnotherDatabase()
    {
        var otherDatabase = IdentityTestDb.Replace("Database=ebadanie", "Database=shared", StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            otherDatabase,
            ReportsTestDb,
            "tcp:test-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void TestResetRejectsASecondServerForTheReportsConnection()
    {
        var otherServer = ReportsTestDb.Replace("test-sql", "other-sql", StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            IdentityTestDb,
            otherServer,
            "tcp:test-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void TestResetRejectsAnUnconfirmedServerTarget()
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Test",
            "SqlServer",
            IdentityTestDb,
            ReportsTestDb,
            "other-sql.database.windows.net|ebadanie"));
    }

    [Fact]
    public void ResetRejectsNonSqlServerProviders()
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseResetPolicy.ResolveTargets(
            "Development",
            "Sqlite",
            IdentityLocalDb,
            ReportsLocalDb,
            TestDatabaseResetPolicy.DevelopmentTarget));
    }
}
