#nullable enable
using Microsoft.Extensions.Hosting;

namespace Ebadanie.Features.MindColors;

internal static class ReportAccessInput
{
    internal const int MaximumLength = 2048;
    private const string FragmentPrefix = "#report=";

    internal static bool IsCode(string value) =>
        value.Length == 43 && value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    internal static bool TryGetCode(
        string input, Uri navigationBaseUri, string? configuredBaseUrl,
        IHostEnvironment environment, out string code)
    {
        code = "";
        if (input.Length > MaximumLength)
            return false;

        var value = input.Trim();
        if (IsCode(value))
        {
            code = value;
            return true;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp)) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) ||
            !uri.Fragment.StartsWith(FragmentPrefix, StringComparison.Ordinal))
            return false;

        var candidate = uri.Fragment[FragmentPrefix.Length..];
        if (!IsCode(candidate))
            return false;

        var current = new Uri(navigationBaseUri, "mindcolors/report");
        var matchesCurrent = MatchesReportUri(uri, current);
        var matchesConfigured = !matchesCurrent && !string.IsNullOrWhiteSpace(configuredBaseUrl) &&
            MatchesReportUri(uri, new Uri(GetPublicBaseUri(configuredBaseUrl, navigationBaseUri, environment), "mindcolors/report"));
        var matchesWwwAlias = !matchesCurrent && !matchesConfigured &&
            MatchesReportUri(current, new Uri("https://ebadanie.com/mindcolors/report")) &&
            MatchesReportUri(uri, new Uri("https://www.ebadanie.com/mindcolors/report"));
        if (!matchesCurrent && !matchesConfigured && !matchesWwwAlias)
            return false;

        code = candidate;
        return true;
    }

    internal static Uri GetPublicBaseUri(string? configured, Uri navigationBaseUri, IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(configured) && environment.IsDevelopment())
            configured = navigationBaseUri.AbsoluteUri;
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp)) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            !uri.AbsolutePath.EndsWith('/'))
            throw new InvalidOperationException("ReportStorage:PublicBaseUrl must be an absolute HTTPS base URL ending in '/'.");
        return uri;
    }

    private static bool MatchesReportUri(Uri actual, Uri expected) =>
        actual.Scheme == expected.Scheme &&
        string.Equals(actual.IdnHost, expected.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        actual.Port == expected.Port &&
        string.Equals(actual.AbsolutePath, expected.AbsolutePath, StringComparison.Ordinal);
}
