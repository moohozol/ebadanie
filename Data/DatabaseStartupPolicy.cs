using Microsoft.Data.SqlClient;

namespace Ebadanie.Data;

public static class DatabaseStartupPolicy
{
    public const string DevelopmentResetTarget = "LocalDB:EbadanieLocal";

    public static void ValidateStartupOperations(
        string environmentName,
        bool resetOnStartup,
        bool autoMigrate)
    {
        if ((resetOnStartup || autoMigrate) &&
            !string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Startup database resets and automatic migrations are allowed only in Development.");
        }
    }

    public static IReadOnlyList<string> ResolveResetTargets(
        string environmentName,
        string databaseProvider,
        string connectionString,
        string configuredTarget)
    {
        ValidateStartupOperations(environmentName, resetOnStartup: true, autoMigrate: false);

        if (!string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Startup reset is supported only for SQL Server targets.");
        }

        var connection = new SqlConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(connection.AttachDBFilename))
        {
            throw new InvalidOperationException("Startup reset does not support attached database files.");
        }

        if (!string.Equals(configuredTarget, DevelopmentResetTarget, StringComparison.Ordinal) ||
            !string.Equals(connection.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(connection.InitialCatalog, "EbadanieLocal", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Development reset is restricted to the configured LocalDB database.");
        }

        return [connectionString];
    }
}
