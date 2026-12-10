#nullable enable

namespace Ebadanie.Features.Eval360.Infrastructure;

internal static class Eval360Helpers
{
    public static string BuildIdentityKey(string? email, string name) =>
        !string.IsNullOrWhiteSpace(email)
            ? $"email:{email.Trim().ToLowerInvariant()}"
            : $"name:{name.Trim().ToLowerInvariant()}";

    public static string NormalizeLanguage(string? languageCode) =>
        string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

    public static T? PickTranslation<T>(IEnumerable<T> items, string languageCode, Func<T, string> getCode)
        where T : class
    {
        var list = items as IReadOnlyList<T> ?? items.ToList();
        return list.FirstOrDefault(t => string.Equals(getCode(t), languageCode, StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault(t => string.Equals(getCode(t), "pl", StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault();
    }
}
