using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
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
    public async Task ExistingReportSurvivesSchemaMigration()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        await using (var db = factory.CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261201000000_CreateReportStorage");
        }

        var reportId = Guid.NewGuid();
        var accessHash = new string('A', 64);
        var expiryTicks = DateTimeOffset.UtcNow.AddYears(1).UtcTicks;
        byte[] payload = [1, 2, 3];
        await database.ExecuteAsync(
            "INSERT INTO dbo.Reports (Id, AccessHash, ExpiresTicks, Payload) VALUES (@id, @accessHash, @expiresTicks, @payload);",
            new SqlParameter("@id", reportId),
            new SqlParameter("@accessHash", accessHash),
            new SqlParameter("@expiresTicks", expiryTicks),
            new SqlParameter("@payload", payload));
        await MigrateAsync(factory);

        await using var migrated = factory.CreateDbContext();
        var preserved = await migrated.Reports.SingleAsync(report => report.Id == reportId);
        Assert.Equal(accessHash, preserved.AccessHash);
        Assert.Equal(expiryTicks, preserved.ExpiresTicks);
        Assert.Equal(payload, preserved.Payload);
        Assert.Contains("20261201180000_MoveReportsToMindColorsSchema", await migrated.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task PlanningMigrationPreservesReportsAndClearsLinkWhenReportExpires()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        await using (var db = factory.CreateDbContext())
            await db.GetService<IMigrator>().MigrateAsync("20261201180000_MoveReportsToMindColorsSchema");

        var reportId = Guid.NewGuid();
        await database.ExecuteAsync(
            "INSERT INTO MindColors.Reports (Id, AccessHash, ExpiresTicks, Payload) VALUES (@id, @hash, @expiry, @payload);",
            new SqlParameter("@id", reportId), new SqlParameter("@hash", new string('A', 64)),
            new SqlParameter("@expiry", 1L), new SqlParameter("@payload", new byte[] { 1, 2, 3 }));
        await MigrateAsync(factory);

        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(new byte[] { 1, 2, 3 }, (await db.Reports.SingleAsync()).Payload);
            db.PlannedSurveys.Add(new PlannedSurvey
            {
                Id = Guid.NewGuid(), AdministratorId = "admin", AdministratorName = "Admin",
                Project = "Projekt", Email = "respondent@example.test", ReportId = reportId,
                CompletedTicks = 1
            });
            await db.SaveChangesAsync();
        }

        await using (var db = factory.CreateDbContext())
            await db.Reports.Where(report => report.Id == reportId).ExecuteDeleteAsync();
        await using (var db = factory.CreateDbContext())
            Assert.Null((await db.PlannedSurveys.SingleAsync()).ReportId);
    }

    [Fact]
    public async Task PlanningMigrationRoundTripPreservesExistingReports()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        const string previous = "20261201180000_MoveReportsToMindColorsSchema";
        const string planning = "20261204070000_CreatePlannedSurveys";
        await using (var db = factory.CreateDbContext())
            await db.GetService<IMigrator>().MigrateAsync(previous);

        var reportId = Guid.NewGuid();
        byte[] payload = [4, 5, 6];
        await database.ExecuteAsync(
            "INSERT INTO MindColors.Reports (Id, AccessHash, ExpiresTicks, Payload) VALUES (@id, @hash, @expiry, @payload);",
            new SqlParameter("@id", reportId), new SqlParameter("@hash", new string('B', 64)),
            new SqlParameter("@expiry", 42L), new SqlParameter("@payload", payload));
        await using (var db = factory.CreateDbContext())
            await db.GetService<IMigrator>().MigrateAsync(planning);
        Assert.True(await database.TableExistsAsync("MindColors", "PlannedSurveys"));
        await using (var db = factory.CreateDbContext())
            Assert.Equal(payload, (await db.Reports.SingleAsync(x => x.Id == reportId)).Payload);

        await using (var db = factory.CreateDbContext())
            await db.GetService<IMigrator>().MigrateAsync(previous);
        Assert.False(await database.TableExistsAsync("MindColors", "PlannedSurveys"));
        await using (var db = factory.CreateDbContext())
            Assert.Equal(payload, (await db.Reports.SingleAsync(x => x.Id == reportId)).Payload);

        await using (var db = factory.CreateDbContext())
            await db.GetService<IMigrator>().MigrateAsync(planning);
        Assert.True(await database.TableExistsAsync("MindColors", "PlannedSurveys"));
        await using (var db = factory.CreateDbContext())
            Assert.Equal(payload, (await db.Reports.SingleAsync(x => x.Id == reportId)).Payload);
    }

    [Fact]
    public async Task LegacyDefaultSchemaReportsTableBlocksInitialMigrationUntilRemoved()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        await database.ExecuteAsync("CREATE TABLE dbo.Reports (Id uniqueidentifier NOT NULL);");

        var migrationError = await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(factory));
        Assert.Contains("Reports", migrationError.Message, StringComparison.Ordinal);

        await database.ExecuteAsync("DROP TABLE IF EXISTS dbo.Reports;");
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        var storage = CreateStorage(factory, TimeProvider.System, keyName: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Theory]
    [InlineData("not-base64")]
    [InlineData("AQID")]
    public async Task InvalidEncryptionKeyFailsBeforeDatabaseAccess(string key)
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        var storage = CreateStorage(factory, TimeProvider.System, keyValue: key);

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Fact]
    public async Task ConflictingEncryptionKeySettingsAreRejected()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        var storage = CreateStorage(
            factory,
            TimeProvider.System,
            legacyKeyValue: Convert.ToBase64String(Enumerable.Repeat((byte)42, 32).ToArray()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.LoadAsync(new string('A', 43)));
    }

    [Fact]
    public async Task ExpiredReportsCannotBeLoadedAndAreDeletedOnTheNextSave()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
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

    [Fact]
    public async Task SaveWithoutAutomaticMigrationDoesNotCreateSchema()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var factory = CreateFactory(database);
        var storage = CreateStorage(factory, TimeProvider.System);

        await Assert.ThrowsAsync<SqlException>(() => storage.SaveAsync(CreateSnapshot()));
        await Assert.ThrowsAsync<SqlException>(() => storage.LoadAsync(new string('A', 43)));
        Assert.False(await database.TableExistsAsync("dbo", "__EFMigrationsHistory"));
        Assert.False(await database.TableExistsAsync("MindColors", "Reports"));
    }

    [Fact]
    public async Task AutomaticMigrationIsRejectedBeforeContextCreation()
    {
        var factory = new TrackingContextFactory();
        var storage = CreateStorage(factory, TimeProvider.System, autoMigrate: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => storage.SaveAsync(CreateSnapshot()));

        Assert.Contains("Automatic database migrations are disabled", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, factory.CreateCount);
    }

    private static TestContextFactory CreateFactory(SqlServerTestDatabase database) =>
        new(new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlServer(database.ConnectionString).Options);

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

    private sealed class TrackingContextFactory : IDbContextFactory<ReportStorageContext>
    {
        public int CreateCount { get; private set; }

        public ReportStorageContext CreateDbContext()
        {
            CreateCount++;
            throw new InvalidOperationException("The database context should not be created.");
        }

        public Task<ReportStorageContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            CreateCount++;
            throw new InvalidOperationException("The database context should not be created.");
        }
    }
}
