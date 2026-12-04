#nullable enable
using System.Data;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.MindColors;

public sealed class PlanningService(
    IDbContextFactory<ReportStorageContext> contexts,
    ReportStorage reports,
    IDataProtectionProvider protection,
    IConfiguration configuration,
    TimeProvider clock)
{
    private readonly IDataProtector protector = protection.CreateProtector("MindColors.Planning.Invitation.v1");
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private void Authorize(ClaimsPrincipal user)
    {
        if (!EntraAuthentication.IsSessionActive(user, configuration, clock.GetUtcNow()))
            throw new UnauthorizedAccessException("The company session is not active.");
    }

    public async Task<List<PlannedSurvey>> ListAsync(ClaimsPrincipal user)
    {
        Authorize(user);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.PlannedSurveys.AsNoTracking()
            .OrderBy(x => x.AdministratorName).ThenBy(x => x.Project)
            .ThenBy(x => x.CompletedTicks != null).ThenBy(x => x.Email).ToListAsync();
    }

    public string? GetCode(ClaimsPrincipal user, PlannedSurvey entry)
    {
        Authorize(user);
        if (entry.CompletedTicks is not null || entry.TokenExpiresTicks is not long expires ||
            expires <= clock.GetUtcNow().UtcTicks ||
            entry.ProtectedToken is null)
            return null;
        return protector.Unprotect(entry.ProtectedToken);
    }

    public async Task<Guid> CreateAsync(ClaimsPrincipal user, string project, string email)
    {
        Authorize(user);
        (project, email) = Validate(project, email);
        var id = user.FindFirst("oid")?.Value;
        var name = user.Identity?.Name;
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128 ||
            string.IsNullOrWhiteSpace(name) || name.Length > 256)
            throw new InvalidOperationException("The company identity has no valid identifier or name.");

        await using var db = await contexts.CreateDbContextAsync();
        var entry = new PlannedSurvey
        {
            Id = Guid.NewGuid(), AdministratorId = id, AdministratorName = name,
            Project = project, Email = email, CreatedTicks = clock.GetUtcNow().UtcTicks
        };
        db.PlannedSurveys.Add(entry);
        await db.SaveChangesAsync();
        return entry.Id;
    }

    public async Task<bool> UpdateAsync(ClaimsPrincipal user, Guid id, string project, string email)
    {
        Authorize(user);
        (project, email) = Validate(project, email);
        await using var db = await contexts.CreateDbContextAsync();
        return await db.PlannedSurveys.Where(x => x.Id == id && x.CompletedTicks == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Project, project)
                .SetProperty(x => x.Email, email)
                .SetProperty(x => x.TokenHash, (string?)null)
                .SetProperty(x => x.ProtectedToken, (string?)null)
                .SetProperty(x => x.TokenExpiresTicks, (long?)null)) == 1;
    }

    public async Task<bool> DeleteAsync(ClaimsPrincipal user, Guid id, bool confirmedCompleted)
    {
        Authorize(user);
        await using var db = await contexts.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var entry = await db.PlannedSurveys.SingleOrDefaultAsync(x => x.Id == id);
        if (entry is null || (entry.CompletedTicks is not null && !confirmedCompleted))
            return false;
        db.PlannedSurveys.Remove(entry);
        if (entry.ReportId is Guid reportId)
            await db.Reports.Where(x => x.Id == reportId).ExecuteDeleteAsync();
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<(string Email, string Token)?> GetInvitationAsync(ClaimsPrincipal user, Guid id)
    {
        Authorize(user);
        await using var db = await contexts.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var entry = await db.PlannedSurveys.SingleOrDefaultAsync(x => x.Id == id && x.CompletedTicks == null);
        if (entry is null)
            return null;
        var now = clock.GetUtcNow();
        string token;
        if (entry.TokenExpiresTicks > now.UtcTicks && entry.ProtectedToken is not null)
            token = protector.Unprotect(entry.ProtectedToken);
        else
        {
            token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            entry.TokenHash = Hash(token);
            entry.ProtectedToken = protector.Protect(token);
            entry.TokenExpiresTicks = now.Add(InvitationLifetime).UtcTicks;
            await db.SaveChangesAsync();
        }
        await transaction.CommitAsync();
        return (entry.Email, token);
    }

    public async Task<bool> IsValidInvitationAsync(string token)
    {
        if (!ReportAccessInput.IsCode(token))
            return false;
        await using var db = await contexts.CreateDbContextAsync();
        var hash = Hash(token);
        var now = clock.GetUtcNow().UtcTicks;
        return await db.PlannedSurveys.AsNoTracking().AnyAsync(x =>
            x.TokenHash == hash && x.TokenExpiresTicks > now && x.CompletedTicks == null);
    }

    public async Task<bool> CompleteAsync(string token, SurveyReportSnapshot snapshot)
    {
        if (!ReportAccessInput.IsCode(token))
            return false;
        await using var db = await contexts.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var hash = Hash(token);
        var now = clock.GetUtcNow().UtcTicks;
        var id = await db.PlannedSurveys.AsNoTracking().Where(x =>
            x.TokenHash == hash && x.TokenExpiresTicks > now && x.CompletedTicks == null)
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync();
        if (id is null)
            return false;
        var report = reports.CreateForPlanning(snapshot);
        var affected = await db.PlannedSurveys
            .Where(x => x.Id == id && x.TokenHash == hash && x.TokenExpiresTicks > now && x.CompletedTicks == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.CompletedTicks, now)
                .SetProperty(x => x.TokenHash, (string?)null)
                .SetProperty(x => x.ProtectedToken, (string?)null)
                .SetProperty(x => x.TokenExpiresTicks, (long?)null));
        if (affected != 1)
            return false;
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        var invitation = await db.PlannedSurveys.SingleAsync(x => x.Id == id);
        invitation.ReportId = report.Id;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<SurveyReportSnapshot?> LoadReportAsync(ClaimsPrincipal user, Guid id)
    {
        Authorize(user);
        return await reports.LoadForPlanningAsync(id);
    }

    private static (string Project, string Email) Validate(string? project, string? email)
    {
        if (project is null || email is null)
            throw new ArgumentException("Project name and email address are required.");
        project = project.Trim();
        email = email.Trim();
        if (project.Length is < 1 or > 256 || project.Any(char.IsControl) ||
            email.Length is < 1 or > 254 || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var address) ||
            !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid project name or email address.");
        return (project, email);
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
}
