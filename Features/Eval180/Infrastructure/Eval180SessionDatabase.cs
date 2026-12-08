#nullable enable

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Ebadanie.Features.Eval180.Infrastructure;

public interface IEval180DbContextFactory
{
    bool IsDemoMode { get; }
    Task<Eval180DbContext> CreateDbContextAsync(CancellationToken cancellationToken = default);
    Task ResetDemoAsync(CancellationToken cancellationToken = default);
}

public sealed class Eval180SessionDatabase(
    IOptions<Eval180StorageOptions> options,
    ILogger<Eval180SessionDatabase> logger)
    : IEval180DbContextFactory, IDisposable, IAsyncDisposable
{
    private readonly Eval180StorageOptions _options = options.Value;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private SqliteConnection? _sqliteConnection;
    private bool _initialized;

    public bool IsDemoMode => !string.Equals(
        _options.StorageMode,
        Eval180StorageOptions.SqlServerMode,
        StringComparison.OrdinalIgnoreCase);

    public async Task<Eval180DbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        if (!IsDemoMode)
        {
            var connectionString = _options.ConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Eval180 SQL Server connection string is not configured.");
            }

            var sqlOptions = new DbContextOptionsBuilder<Eval180DbContext>()
                .UseSqlServer(connectionString)
                .Options;
            return new Eval180DbContext(sqlOptions);
        }

        await EnsureDemoInitializedAsync(cancellationToken);

        var sqliteOptions = new DbContextOptionsBuilder<Eval180DbContext>()
            .UseSqlite(_sqliteConnection!)
            .Options;
        return new Eval180DbContext(sqliteOptions);
    }

    public async Task ResetDemoAsync(CancellationToken cancellationToken = default)
    {
        if (!IsDemoMode)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_sqliteConnection is not null)
            {
                await _sqliteConnection.DisposeAsync();
                _sqliteConnection = null;
            }
            _initialized = false;
        }
        finally
        {
            _initLock.Release();
        }
    }

    private async Task EnsureDemoInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized && _sqliteConnection is not null)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized && _sqliteConnection is not null)
            {
                return;
            }

            _sqliteConnection = new SqliteConnection("DataSource=:memory:");
            await _sqliteConnection.OpenAsync(cancellationToken);

            var dbOptions = new DbContextOptionsBuilder<Eval180DbContext>()
                .UseSqlite(_sqliteConnection)
                .Options;

            await using var context = new Eval180DbContext(dbOptions);
            await context.Database.EnsureCreatedAsync(cancellationToken);
            await Eval180Seeder.SeedAsync(context, _options.SeedDataPath, logger, cancellationToken);
            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public void Dispose()
    {
        _sqliteConnection?.Dispose();
        _sqliteConnection = null;
        _initLock.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_sqliteConnection is not null)
        {
            await _sqliteConnection.DisposeAsync();
            _sqliteConnection = null;
        }
        _initLock.Dispose();
    }
}
