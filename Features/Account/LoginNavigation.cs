#nullable enable
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Ebadanie.Features.Account;

internal static class LoginNavigation
{
    public static string GetUrl(NavigationManager navigationManager, string? culture = null)
    {
        var relativeUrl = navigationManager.ToBaseRelativePath(navigationManager.Uri).TrimStart('/');
        var returnUrl = string.IsNullOrEmpty(relativeUrl) ? "/" : $"/{relativeUrl}";
        var loginPath = navigationManager.ToAbsoluteUri("Account/Login").PathAndQuery;
        var language = culture is "pl" or "en" or "uk"
            ? culture
            : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (language is not ("pl" or "en" or "uk"))
            language = "pl";
        return $"{loginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}&culture={language}";
    }
}
