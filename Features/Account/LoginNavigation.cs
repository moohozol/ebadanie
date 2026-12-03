using Microsoft.AspNetCore.Components;

namespace Ebadanie.Features.Account;

internal static class LoginNavigation
{
    public static string GetUrl(NavigationManager navigationManager)
    {
        var relativeUrl = navigationManager.ToBaseRelativePath(navigationManager.Uri).TrimStart('/');
        var returnUrl = string.IsNullOrEmpty(relativeUrl) ? "/" : $"/{relativeUrl}";
        var loginPath = navigationManager.ToAbsoluteUri("Account/Login").PathAndQuery;
        return $"{loginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}";
    }
}
