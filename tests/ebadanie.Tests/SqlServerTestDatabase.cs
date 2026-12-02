using System.Data;
using System.Net;
using Microsoft.Data.SqlClient;

namespace Ebadanie.Tests;

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    private readonly string masterConnectionString;
    private readonly string databaseName;

    private SqlServerTestDatabase(string masterConnectionString, string databaseName)
    {
        this.masterConnectionString = masterConnectionString;
        this.databaseName = databaseName;
        ConnectionString = CreateConnectionString(masterConnectionString, databaseName);
    }

    public string ConnectionString { get; }

    public static string CreateConnectionString(string databaseName)
    {
        var masterConnectionString = GetMasterConnectionString();
        return CreateConnectionString(masterConnectionString, databaseName);
    }

    public static async Task<SqlServerTestDatabase> CreateAsync()
    {
        var masterConnectionString = GetMasterConnectionString();
        await WaitForServerAsync(masterConnectionString);

        var databaseName = $"EbadanieTest_{Guid.NewGuid():N}";
        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE {new SqlCommandBuilder().QuoteIdentifier(databaseName)};";
        await command.ExecuteNonQueryAsync();

        return new SqlServerTestDatabase(masterConnectionString, databaseName);
    }

    public async Task ExecuteAsync(string commandText, params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<bool> TableExistsAsync(string schemaName, string tableName)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM sys.tables AS t
            JOIN sys.schemas AS s ON s.schema_id = t.schema_id
            WHERE s.name = @schemaName AND t.name = @tableName;
            """;
        command.Parameters.Add(new SqlParameter("@schemaName", SqlDbType.NVarChar, 128) { Value = schemaName });
        command.Parameters.Add(new SqlParameter("@tableName", SqlDbType.NVarChar, 128) { Value = tableName });
        return (int)(await command.ExecuteScalarAsync())! > 0;
    }

    public async ValueTask DisposeAsync()
    {
        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"IF DB_ID(@databaseName) IS NOT NULL DROP DATABASE {new SqlCommandBuilder().QuoteIdentifier(databaseName)};";
        command.Parameters.Add(new SqlParameter("@databaseName", SqlDbType.NVarChar, 128) { Value = databaseName });
        await command.ExecuteNonQueryAsync();
    }

    private static string GetMasterConnectionString()
    {
        var configuredConnectionString = Environment.GetEnvironmentVariable("EBADANIE_TEST_SQLSERVER");
        var builder = string.IsNullOrWhiteSpace(configuredConnectionString)
            ? CreateLocalDbConnectionString()
            : new SqlConnectionStringBuilder(configuredConnectionString);

        if (!IsLoopbackDataSource(builder.DataSource))
        {
            throw new InvalidOperationException("Integration tests may connect only to a local SQL Server instance.");
        }

        builder.InitialCatalog = "master";
        builder.Pooling = false;
        builder.TrustServerCertificate = true;
        return builder.ConnectionString;
    }

    private static SqlConnectionStringBuilder CreateLocalDbConnectionString()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException(
                "Set EBADANIE_TEST_SQLSERVER to a local SQL Server connection string before running integration tests.");
        }

        return new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = false
        };
    }

    private static string CreateConnectionString(string masterConnectionString, string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(masterConnectionString)
        {
            InitialCatalog = databaseName,
            Pooling = false
        };
        return builder.ConnectionString;
    }

    private static bool IsLoopbackDataSource(string dataSource)
    {
        var normalized = dataSource.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase)
            ? dataSource[4..]
            : dataSource;
        var host = normalized.Split(new[] { ',', '\\' }, 2)[0].Trim('[', ']');
        return host.Equals(".", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("(local)", StringComparison.OrdinalIgnoreCase) ||
            host.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);
    }

    private static async Task WaitForServerAsync(string connectionString)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();
                return;
            }
            catch (SqlException) when (attempt < 59)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }
}
