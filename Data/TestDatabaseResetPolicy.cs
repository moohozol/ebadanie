using Microsoft.Data.SqlClient;

namespace Ebadanie.Data;

public static class TestDatabaseResetPolicy
{
    public const string DevelopmentTarget = "LocalDB:EbadanieLocal";

    public static IReadOnlyList<string> ResolveTargets(
        string environmentName,
        string databaseProvider,
        string connectionString,
        string configuredTarget)
    {
        if (!string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Startup reset is supported only for SQL Server targets.");
        }

        var connection = ParseConnection(connectionString);
        if (!string.IsNullOrWhiteSpace(connection.AttachDBFilename))
        {
            throw new InvalidOperationException("Startup reset does not support attached database files.");
        }

        if (string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(configuredTarget, DevelopmentTarget, StringComparison.Ordinal) ||
                !string.Equals(connection.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(connection.InitialCatalog, "EbadanieLocal", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Development reset is restricted to the configured LocalDB database.");
            }

            return [connectionString];
        }

        if (!string.Equals(environmentName, "Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Startup reset is allowed only in Development or an explicitly configured Test environment.");
        }

        if (!string.Equals(connection.InitialCatalog, "ebadanie", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Test reset requires the application connection to target the ebadanie database.");
        }

        var expectedTarget = $"{connection.DataSource}|{connection.InitialCatalog}";
        if (!string.Equals(configuredTarget, expectedTarget, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Database:ResetTarget must exactly match the configured test server and database.");
        }

        return [connectionString];
    }

    private static SqlConnectionStringBuilder ParseConnection(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) || string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            throw new InvalidOperationException("Startup reset requires an explicit SQL Server and database in the application connection string.");
        }

        return builder;
    }
}
