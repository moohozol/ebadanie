using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Ebadanie.Data;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

public sealed class ReportStorageTests
{
    [Fact]
    public void ManagedIdentityAuthenticationProviderIsAvailable()
    {
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity));
    }

    [Fact]
    public async Task ExistingSqliteReportSurvivesSchemaMigration()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await using (var db = factory.CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261201000000_CreateReportStorage");
        }

        var storage = CreateStorage(factory, TimeProvider.System);
        var code = await storage.SaveAsync(CreateSnapshot());
        await MigrateAsync(factory);
        var restored = await storage.LoadAsync(code);

        Assert.NotNull(restored);
        Assert.Equal("private trait", restored.Answers[0].RankedTraitIds[0]);
        await using var migrated = factory.CreateDbContext();
        Assert.Contains("20261201180000_MoveReportsToMindColorsSchema", await migrated.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task StartupResetHandlesLegacyDefaultSchemaReportsTable()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE Reports (Id TEXT NOT NULL)");
        }

        var migrationError = await Assert.ThrowsAsync<SqliteException>(() => MigrateAsync(factory));
        Assert.Contains("already exists", migrationError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Reports", migrationError.Message, StringComparison.Ordinal);

        var resetCommand = (string)typeof(ApplicationDatabaseStartupService)
            .GetField("ResetTablesCommand", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetRawConstantValue()!;
        Assert.Contains(
            "IF OBJECT_ID(N'[dbo].[Reports]', N'U') IS NOT NULL DROP TABLE [dbo].[Reports];",
            resetCommand,
            StringComparison.Ordinal);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS Reports");
        }

        await MigrateAsync(factory);
        await using var migrated = factory.CreateDbContext();
        Assert.Contains("20261201000000_CreateReportStorage", await migrated.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public void SqlServerMigrationMovesExistingTableToMindColorsSchema()
    {
        using var db = new ReportStorageContext(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlServer("Server=localhost;Database=unused;Integrated Security=true;TrustServerCertificate=true").Options);
        var sql = db.GetService<IMigrator>().GenerateScript(
            "20261201000000_CreateReportStorage", "20261201180000_MoveReportsToMindColorsSchema");

        Assert.Contains("ALTER SCHEMA [MindColors] TRANSFER [dbo].[Reports]", sql);
        var entity = db.Model.FindEntityType(typeof(StoredSurveyReport))!;
        Assert.Equal("MindColors", entity.GetSchema());
        Assert.Equal("Reports", entity.GetTableName());
    }

    [Fact]
    public async Task SavesEncryptedSnapshotAndRestoresItWithOnlyTheCorrectCode()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var clock = new TestClock(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var storage = CreateStorage(factory, clock);
        var snapshot = CreateSnapshot();

        var code = await storage.SaveAsync(snapshot);
        var restored = await CreateStorage(factory, clock).LoadAsync(code);

        Assert.Equal(43, code.Length);
        Assert.NotNull(restored);
        Assert.Equal(snapshot.Result.Scores, restored.Result.Scores);
        Assert.Equal(snapshot.Recommendations.SelectMany(item => item.Traits), restored.Recommendations.SelectMany(item => item.Traits));
        Assert.Equal(snapshot.Answers.SelectMany(item => item.RankedTraitIds), restored.Answers.SelectMany(item => item.RankedTraitIds));
        Assert.Null(await storage.LoadAsync(new string('A', 43)));
        Assert.Null(await storage.LoadAsync(code + "x"));

        await using var db = factory.CreateDbContext();
        var row = await db.Reports.SingleAsync();
        Assert.NotEqual(code, row.AccessHash);
        Assert.DoesNotContain("private trait", Encoding.UTF8.GetString(row.Payload));
        Assert.DoesNotContain(code, Encoding.UTF8.GetString(row.Payload));
    }

    [Fact]
    public async Task ExistingEncryptedReportLoadsWithRenamedEncryptionSetting()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var clock = new TestClock(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

        var legacyStorage = CreateStorage(factory, clock, keyName: "ReportStorage:EncryptionKey");
        var code = await legacyStorage.SaveAsync(CreateSnapshot());
        var renamedStorage = CreateStorage(factory, clock);

        var restored = await renamedStorage.LoadAsync(code);

        Assert.NotNull(restored);
        Assert.Equal("private trait", restored.Answers[0].RankedTraitIds[0]);
    }

    [Fact]
    public async Task IncorrectEncryptionKeyCannotDecryptExistingReport()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var clock = new TestClock(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var storage = CreateStorage(factory, clock);
        var code = await storage.SaveAsync(CreateSnapshot());
        var incorrectKey = Convert.ToBase64String(Enumerable.Repeat((byte)42, 32).ToArray());
        var storageWithIncorrectKey = CreateStorage(factory, clock, keyValue: incorrectKey);

        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => storageWithIncorrectKey.LoadAsync(code));
    }

    [Fact]
    public async Task LegacyEncryptionSettingRemainsSupportedDuringConfigurationMigration()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var storage = CreateStorage(factory, TimeProvider.System, keyName: "ReportStorage:EncryptionKey");

        var code = await storage.SaveAsync(CreateSnapshot());
        var restored = await storage.LoadAsync(code);

        Assert.NotNull(restored);
        Assert.Equal("private trait", restored.Answers[0].RankedTraitIds[0]);
    }

    [Fact]
    public async Task MissingEncryptionKeyFailsBeforeDatabaseAccess()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        var storage = CreateStorage(factory, TimeProvider.System, keyName: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Theory]
    [InlineData("not-base64")]
    [InlineData("AQID")]
    public async Task InvalidEncryptionKeyFailsBeforeDatabaseAccess(string key)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        var storage = CreateStorage(factory, TimeProvider.System, keyValue: key);

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Fact]
    public async Task ConflictingEncryptionKeySettingsAreRejected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        var storage = CreateStorage(
            factory,
            TimeProvider.System,
            legacyKeyValue: Convert.ToBase64String(Enumerable.Repeat((byte)42, 32).ToArray()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Fact]
    public async Task ExpiredReportsCannotBeLoadedAndAreDeletedOnTheNextSave()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var clock = new TestClock(new DateTimeOffset(2024, 2, 29, 12, 0, 0, TimeSpan.Zero));
        var storage = CreateStorage(factory, clock);
        var oldCode = await storage.SaveAsync(CreateSnapshot());
        clock.Now = clock.Now.AddYears(1).AddTicks(1);
        Assert.Null(await storage.LoadAsync(oldCode));

        var newCode = await storage.SaveAsync(CreateSnapshot());
        Assert.NotNull(await storage.LoadAsync(newCode));
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Reports.CountAsync());
    }

    [Fact]
    public async Task SwappingEncryptedPayloadsBetweenCodesIsRejected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        await MigrateAsync(factory);
        var storage = CreateStorage(factory, TimeProvider.System);
        var firstCode = await storage.SaveAsync(CreateSnapshot());
        var secondCode = await storage.SaveAsync(CreateSnapshot());
        await using (var db = factory.CreateDbContext())
        {
            var firstHash = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(firstCode)));
            var secondHash = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(secondCode)));
            var first = await db.Reports.SingleAsync(report => report.AccessHash == firstHash);
            var second = await db.Reports.SingleAsync(report => report.AccessHash == secondHash);
            first.Payload = second.Payload;
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(() => storage.LoadAsync(firstCode));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AutomaticMigrationRequiresExplicitOptIn(bool autoMigrate)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestContextFactory(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlite(connection).Options);
        var storage = CreateStorage(factory, TimeProvider.System, autoMigrate);

        if (autoMigrate)
        {
            var code = await storage.SaveAsync(CreateSnapshot());
            Assert.NotNull(await storage.LoadAsync(code));
        }
        else
        {
            await Assert.ThrowsAsync<SqliteException>(() => storage.SaveAsync(CreateSnapshot()));
            await Assert.ThrowsAsync<SqliteException>(() => storage.LoadAsync(new string('A', 43)));
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Reports', '__EFMigrationsHistory')";
            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
        }
    }

    private static async Task MigrateAsync(IDbContextFactory<ReportStorageContext> factory)
    {
        await using var db = factory.CreateDbContext();
        await db.Database.MigrateAsync();
    }

    private static ReportStorage CreateStorage(
        IDbContextFactory<ReportStorageContext> factory,
        TimeProvider clock,
        bool autoMigrate = false,
        string? keyName = "EbadanieStorage:EncryptionKey",
        string? keyValue = null,
        string? legacyKeyValue = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["Database:AutoMigrate"] = autoMigrate.ToString()
        };
        var defaultKey = Convert.ToBase64String(Enumerable.Range(0, 32).Select(value => (byte)value).ToArray());
        if (keyName is not null)
        {
            values[keyName] = keyValue ?? defaultKey;
        }
        if (legacyKeyValue is not null)
        {
            values["ReportStorage:EncryptionKey"] = legacyKeyValue;
        }
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ReportStorage(factory, config, clock);
    }

    private static SurveyReportSnapshot CreateSnapshot() => new(
        "en",
        [new SurveyRowAnswer("row", ["private trait"], true)],
        new SurveyResult([new SurveyColorScore(SurveyColor.Red, 42, 70, 1)], SurveyColor.Red),
        new Dictionary<SurveyColor, SurveyScoreLevel> { [SurveyColor.Red] = SurveyScoreLevel.High },
        [new SurveyRecommendation(SurveyColor.Red, 4, [new SurveyRecommendationTrait("private trait", "private description")])]);

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestContextFactory(DbContextOptions<ReportStorageContext> options) : IDbContextFactory<ReportStorageContext>
    {
        public ReportStorageContext CreateDbContext() => new(options);
    }
}
