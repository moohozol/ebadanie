#nullable enable
using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ebadanie.Features.Account;

public sealed class AccountController(IConfiguration configuration, ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet("/login")]
    [HttpGet("/Account/Login")]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        var schemes = HttpContext.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
        if (!EntraAuthentication.IsConfigured(configuration) ||
            await schemes.GetSchemeAsync(OpenIdConnectDefaults.AuthenticationScheme) is null)
        {
            logger.LogError("Microsoft Entra sign-in is unavailable because its configuration is incomplete.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var target = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
        var culture = GetSupportedCulture(CultureInfo.CurrentUICulture);
        var cultureRedirect = $"/Culture/SetCulture?culture={Uri.EscapeDataString(culture)}" +
            $"&redirectUri={Uri.EscapeDataString(target)}";
        return Challenge(new AuthenticationProperties { RedirectUri = cultureRedirect },
            OpenIdConnectDefaults.AuthenticationScheme);
    }

    [HttpPost("/Account/Logout")]
    [ValidateAntiForgeryToken]
    [Authorize]
    public IActionResult Logout()
    {
        return SignOut(new AuthenticationProperties { RedirectUri = "/" },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);
    }

    private static string GetSupportedCulture(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName is "pl" or "en" or "uk"
            ? culture.TwoLetterISOLanguageName
            : "pl";
}
