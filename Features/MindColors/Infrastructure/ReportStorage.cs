#nullable enable

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ebadanie.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.MindColors;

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
        ValidateNoAutomaticDatabaseOperations();
        var key = GetEncryptionKey();
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));
        var hash = Hash(token);
        var payload = Encrypt(JsonSerializer.SerializeToUtf8Bytes(snapshot), key, hash);
        var now = clock.GetUtcNow();
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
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

    internal StoredSurveyReport CreateForPlanning(SurveyReportSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidateNoAutomaticDatabaseOperations();
        var hash = Hash(WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes)));
        return new StoredSurveyReport
        {
            Id = Guid.NewGuid(),
            AccessHash = hash,
            ExpiresTicks = clock.GetUtcNow().AddYears(1).UtcTicks,
            Payload = Encrypt(JsonSerializer.SerializeToUtf8Bytes(snapshot), GetEncryptionKey(), hash)
        };
    }

    internal async Task<SurveyReportSnapshot?> LoadForPlanningAsync(Guid invitationId, CancellationToken cancellationToken = default)
    {
        ValidateNoAutomaticDatabaseOperations();
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcTicks;
        var report = await (from invitation in db.PlannedSurveys.AsNoTracking()
                            join item in db.Reports.AsNoTracking() on invitation.ReportId equals item.Id
                            where invitation.Id == invitationId && invitation.CompletedTicks != null &&
                                  item.ExpiresTicks > now
                            select item).SingleOrDefaultAsync(cancellationToken);
        return report is null ? null :
            JsonSerializer.Deserialize<SurveyReportSnapshot>(Decrypt(report.Payload, GetEncryptionKey(), report.AccessHash))
            ?? throw new InvalidDataException("The saved report is empty.");
    }

    public async Task<SurveyReportSnapshot?> LoadAsync(string token, CancellationToken cancellationToken = default)
    {
        if (!ReportAccessInput.IsCode(token))
        {
            return null;
        }

        ValidateNoAutomaticDatabaseOperations();
        var key = GetEncryptionKey();
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);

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

    private void ValidateNoAutomaticDatabaseOperations()
    {
        DatabaseStartupPolicy.ValidateStartupOperations(
            configuration.GetValue<bool>("Database:ResetOnStartup"),
            configuration.GetValue<bool>("Database:AutoMigrate"));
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
