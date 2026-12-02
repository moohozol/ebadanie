#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ebadanie.Features.MindColors;

public sealed class ReportStorageContext(DbContextOptions<ReportStorageContext> options) : DbContext(options)
{
    public DbSet<StoredSurveyReport> Reports => Set<StoredSurveyReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<StoredSurveyReport>().ToTable("Reports", "MindColors");
        builder.Entity<StoredSurveyReport>().HasKey(report => report.Id);
        builder.Entity<StoredSurveyReport>().Property(report => report.AccessHash).HasMaxLength(64).IsRequired();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.AccessHash).IsUnique();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.ExpiresTicks);
        builder.Entity<StoredSurveyReport>().Property(report => report.Payload).IsRequired();
    }
}

public sealed class StoredSurveyReport
{
    public Guid Id { get; set; }
    public string AccessHash { get; set; } = "";
    public long ExpiresTicks { get; set; }
    public byte[] Payload { get; set; } = [];
}

[DbContext(typeof(ReportStorageContext))]
[Migration("20261201000000_CreateReportStorage")]
public sealed class CreateReportStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Reports",
            columns: table => new
            {
                Id = table.Column<Guid>(nullable: false),
                AccessHash = table.Column<string>(maxLength: 64, nullable: false),
                ExpiresTicks = table.Column<long>(nullable: false),
                Payload = table.Column<byte[]>(nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Reports", x => x.Id));
        migrationBuilder.CreateIndex("IX_Reports_AccessHash", "Reports", "AccessHash", unique: true);
        migrationBuilder.CreateIndex("IX_Reports_ExpiresTicks", "Reports", "ExpiresTicks");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("Reports");
}

[DbContext(typeof(ReportStorageContext))]
[Migration("20261201180000_MoveReportsToMindColorsSchema")]
public sealed class MoveReportsToMindColorsSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            return;
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");

        migrationBuilder.EnsureSchema("MindColors");
        migrationBuilder.RenameTable(name: "Reports", schema: "dbo", newSchema: "MindColors");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            return;
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");

        migrationBuilder.RenameTable(name: "Reports", schema: "MindColors", newSchema: "dbo");
    }
}

public sealed class ReportStorage(
    IDbContextFactory<ReportStorageContext> contexts,
    IConfiguration configuration,
    TimeProvider clock)
{
    private const int TokenBytes = 32;
    private const string EncryptionKeySetting = "EbadanieStorage:EncryptionKey";
    private const string LegacyEncryptionKeySetting = "ReportStorage:EncryptionKey";

    public async Task<string> SaveAsync(SurveyReportSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var key = GetEncryptionKey();
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));
        var hash = Hash(token);
        var payload = Encrypt(JsonSerializer.SerializeToUtf8Bytes(snapshot), key, hash);
        var now = clock.GetUtcNow();
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        if (configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Reports.Where(report => report.ExpiresTicks <= now.UtcTicks).ExecuteDeleteAsync(cancellationToken);
        db.Reports.Add(new StoredSurveyReport
        {
            Id = Guid.NewGuid(),
            AccessHash = hash,
            ExpiresTicks = now.AddYears(1).UtcTicks,
            Payload = payload
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return token;
    }

    public async Task<SurveyReportSnapshot?> LoadAsync(string token, CancellationToken cancellationToken = default)
    {
        if (token.Length != 43 || token.Any(character =>
                !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_')))
        {
            return null;
        }

        var key = GetEncryptionKey();
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        if (configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        var hash = Hash(token);
        var now = clock.GetUtcNow().UtcTicks;
        var payload = await db.Reports.AsNoTracking()
            .Where(report => report.AccessHash == hash && report.ExpiresTicks > now)
            .Select(report => report.Payload)
            .SingleOrDefaultAsync(cancellationToken);
        return payload is null ? null :
            JsonSerializer.Deserialize<SurveyReportSnapshot>(Decrypt(payload, key, hash))
            ?? throw new InvalidDataException("The saved report is empty.");
    }

    private byte[] GetEncryptionKey()
    {
        var value = configuration[EncryptionKeySetting];
        var legacyValue = configuration[LegacyEncryptionKeySetting];
        if (value is not null && legacyValue is not null &&
            !string.Equals(value, legacyValue, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{EncryptionKeySetting} and {LegacyEncryptionKeySetting} must match while both are configured; key rotation is not supported.");
        }

        value ??= legacyValue;
        try
        {
            var key = Convert.FromBase64String(value ?? "");
            if (key.Length == 32)
            {
                return key;
            }
        }
        catch (FormatException)
        {
        }

        throw new InvalidOperationException(
            $"{EncryptionKeySetting} (or legacy {LegacyEncryptionKeySetting}) must be a persistent, secret 32-byte Base64 key.");
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    private static byte[] Encrypt(byte[] plaintext, byte[] key, string accessHash)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var result = new byte[1 + nonce.Length + 16 + plaintext.Length];
        result[0] = 1;
        nonce.CopyTo(result, 1);
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plaintext, result.AsSpan(29), result.AsSpan(13, 16), Encoding.ASCII.GetBytes(accessHash));
        return result;
    }

    private static byte[] Decrypt(byte[] payload, byte[] key, string accessHash)
    {
        if (payload.Length < 29 || payload[0] != 1)
        {
            throw new InvalidDataException("The saved report has an unsupported format.");
        }
        var plaintext = new byte[payload.Length - 29];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(payload.AsSpan(1, 12), payload.AsSpan(29), payload.AsSpan(13, 16), plaintext, Encoding.ASCII.GetBytes(accessHash));
        return plaintext;
    }
}
