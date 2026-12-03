using Ebadanie.Data;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ebadanie.Tests;

public sealed class DatabaseStartupPolicyTests
{
    [Fact]
    public void MissingStartupOperationFlagsDefaultToFalse()
    {
        var configuration = new ConfigurationBuilder().Build();

        var resetOnStartup = configuration.GetValue<bool>("Database:ResetOnStartup");
        var autoMigrate = configuration.GetValue<bool>("Database:AutoMigrate");

        Assert.False(resetOnStartup);
        Assert.False(autoMigrate);
        DatabaseStartupPolicy.ValidateStartupOperations(resetOnStartup, autoMigrate);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnyStartupResetOrAutomaticMigrationIsRejected(bool resetOnStartup, bool autoMigrate)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseStartupPolicy.ValidateStartupOperations(resetOnStartup, autoMigrate));

        Assert.Contains("disabled", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
