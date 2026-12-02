using Microsoft.Data.SqlClient;

namespace Ebadanie.Data;

public static class TestDatabaseResetPolicy
{
    public const string DevelopmentTarget = "LocalDB:MindColorsLocal+MindColorsReportsLocal";

    public static IReadOnlyList<string> ResolveTargets(
        string environmentName,
        string databaseProvider,
        string identityConnection,
        string reportsConnection,
        string configuredTarget)
    {
        if (!string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Startup reset is supported only for SQL Server targets.");
        }

        var identity = ParseConnection(identityConnection);
        var reports = ParseConnection(reportsConnection);
        if (!string.IsNullOrWhiteSpace(identity.AttachDBFilename) ||
            !string.IsNullOrWhiteSpace(reports.AttachDBFilename))
        {
            throw new InvalidOperationException("Startup reset does not support attached database files.");
        }

        if (string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(configuredTarget, DevelopmentTarget, StringComparison.Ordinal) ||
                !string.Equals(identity.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(reports.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(identity.InitialCatalog, "MindColorsLocal", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(reports.InitialCatalog, "MindColorsReportsLocal", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Development reset is restricted to the two configured LocalDB databases.");
            }

            return [identityConnection, reportsConnection];
        }

        if (!string.Equals(environmentName, "Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Startup reset is allowed only in Development or an explicitly configured Test environment.");
        }

        if (!string.Equals(identity.InitialCatalog, "ebadanie", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(reports.InitialCatalog, "ebadanie", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(identity.DataSource, reports.DataSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Test reset requires both application contexts to target the same ebadanie database.");
        }

        var expectedTarget = $"{identity.DataSource}|{identity.InitialCatalog}";
        if (!string.Equals(configuredTarget, expectedTarget, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Database:ResetTarget must exactly match the configured test server and database.");
        }

        return [identityConnection];
    }

    private static SqlConnectionStringBuilder ParseConnection(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) || string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            throw new InvalidOperationException("Startup reset requires an explicit SQL Server and database in both connection strings.");
        }

        return builder;
    }
}
