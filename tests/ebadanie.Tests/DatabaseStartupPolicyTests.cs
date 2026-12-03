using Ebadanie.Data;
using Xunit;

namespace Ebadanie.Tests;

public sealed class DatabaseStartupPolicyTests
{
    private const string LocalDbConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=EbadanieLocal;Integrated Security=true;TrustServerCertificate=true";
    private const string ProductionConnection =
        "Server=tcp:production-sql.database.windows.net,1433;Database=ebadanie;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False";

    [Fact]
    public void DevelopmentResetAllowsOnlyTheConfiguredLocalDbDatabase()
    {
        var targets = DatabaseStartupPolicy.ResolveResetTargets(
            "Development",
            "SqlServer",
            LocalDbConnection,
            DatabaseStartupPolicy.DevelopmentResetTarget);

        Assert.Equal([LocalDbConnection], targets);
    }

    [Theory]
    [InlineData("Test")]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ResetAndAutomaticMigrationsAreRejectedOutsideDevelopment(string environment)
    {
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseStartupPolicy.ValidateStartupOperations(environment, resetOnStartup: true, autoMigrate: false));
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseStartupPolicy.ValidateStartupOperations(environment, resetOnStartup: false, autoMigrate: true));
    }

    [Theory]
    [InlineData("Test")]
    [InlineData("Production")]
    public void RemoteResetIsRejectedEvenWhenItsTargetMatches(string environment)
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseStartupPolicy.ResolveResetTargets(
            environment,
            "SqlServer",
            ProductionConnection,
            "tcp:production-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void DevelopmentResetRejectsAConnectionToAnotherDatabase()
    {
        var otherDatabase = LocalDbConnection.Replace("EbadanieLocal", "shared", StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => DatabaseStartupPolicy.ResolveResetTargets(
            "Development",
            "SqlServer",
            otherDatabase,
            DatabaseStartupPolicy.DevelopmentResetTarget));
    }

    [Fact]
    public void DevelopmentResetRejectsAProductionServerEvenWithAMatchingTarget()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseStartupPolicy.ResolveResetTargets(
            "Development",
            "SqlServer",
            ProductionConnection,
            "tcp:production-sql.database.windows.net,1433|ebadanie"));
    }

    [Fact]
    public void DevelopmentResetRejectsAnUnconfirmedTarget()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseStartupPolicy.ResolveResetTargets(
            "Development",
            "SqlServer",
            LocalDbConnection,
            "LocalDB:OtherDatabase"));
    }

    [Fact]
    public void ResetRejectsNonSqlServerProviders()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseStartupPolicy.ResolveResetTargets(
            "Development",
            "PostgreSql",
            LocalDbConnection,
            DatabaseStartupPolicy.DevelopmentResetTarget));
    }
}
