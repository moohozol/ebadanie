#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Languages;

public sealed record LanguageDto(string Code, string Name, bool IsDefault, int DisplayOrder);

public static class Eval360Languages
{
    public const string DefaultCode = "pl";

    public static readonly IReadOnlyList<string> SupportedCodes = ["pl", "en", "uk"];

    public static bool IsSupported(string? code) =>
        !string.IsNullOrWhiteSpace(code) &&
        SupportedCodes.Contains(code.Trim(), StringComparer.OrdinalIgnoreCase);

    public static string NormalizeOrDefault(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return DefaultCode;
        }

        var normalized = code.Trim().ToLowerInvariant();
        return SupportedCodes.Contains(normalized, StringComparer.Ordinal) ? normalized : DefaultCode;
    }
}

public sealed class LanguageService(IEval360DbContextFactory dbFactory)
{
    public async Task<IReadOnlyList<LanguageDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SupportedLanguages
            .AsNoTracking()
            .Where(x => Eval360Languages.SupportedCodes.Contains(x.Code))
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Code)
            .Select(x => new LanguageDto(x.Code, x.Name, x.IsDefault, x.DisplayOrder))
            .ToListAsync(cancellationToken);
    }
}
