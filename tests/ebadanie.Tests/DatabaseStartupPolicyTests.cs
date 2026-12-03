using Ebadanie.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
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

    [Fact]
    public async Task ProductionStartupDoesNotResolveDatabaseServicesWhenStartupOperationsAreDisabled()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:ResetOnStartup"] = "false",
            ["Database:AutoMigrate"] = "false"
        }).Build();
        var scopeFactory = new TrackingScopeFactory();
        var service = new ApplicationDatabaseStartupService(configuration, new TestEnvironment("Production"), scopeFactory);

        await service.StartAsync(CancellationToken.None);

        Assert.Equal(0, scopeFactory.ScopeCount);
    }

    [Theory]
    [InlineData("true", "false")]
    [InlineData("false", "true")]
    public async Task ProductionStartupRejectsResetAndMigrationBeforeResolvingDatabaseServices(
        string resetOnStartup,
        string autoMigrate)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:ResetOnStartup"] = resetOnStartup,
            ["Database:AutoMigrate"] = autoMigrate
        }).Build();
        var scopeFactory = new TrackingScopeFactory();
        var service = new ApplicationDatabaseStartupService(configuration, new TestEnvironment("Production"), scopeFactory);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.StartAsync(CancellationToken.None));

        Assert.Contains("allowed only in Development", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, scopeFactory.ScopeCount);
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

    private sealed class TrackingScopeFactory : IServiceScopeFactory
    {
        public int ScopeCount { get; private set; }

        public IServiceScope CreateScope()
        {
            ScopeCount++;
            throw new InvalidOperationException("Database services must not be resolved in this test.");
        }
    }

    private sealed class TestEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ebadanie.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
