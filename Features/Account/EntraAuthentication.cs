#nullable enable
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;

namespace Ebadanie.Features.Account;

public static class EntraAuthentication
{
    private const string SessionExpiresClaim = "urn:ebadanie:session-expires";
    internal const string UiLocalesProperty = "ui_locales";

    public static void AddEntraAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var configured = IsConfigured(configuration);
        var tenantId = configured ? Guid.Parse(configuration["AzureAd:TenantId"]!) : Guid.Empty;
        var authentication = services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = configured
                    ? OpenIdConnectDefaults.AuthenticationScheme
                    : CookieAuthenticationDefaults.AuthenticationScheme;
            });
        if (configured)
        {
            authentication.AddMicrosoftIdentityWebApp(options =>
            {
                options.Instance = "https://login.microsoftonline.com/";
                options.TenantId = configuration["AzureAd:TenantId"] ?? "";
                options.ClientId = configuration["AzureAd:ClientId"] ?? "";
                options.ClientSecret = configuration["AzureAd:ClientSecret"];
                options.CallbackPath = "/signin-oidc";
                options.SignedOutCallbackPath = "/signout-callback-oidc";
                options.ResponseType = "code";
                options.UsePkce = true;
                options.SaveTokens = false;
                options.UseTokenLifetime = false;
                options.MapInboundClaims = false;
            });
        }
        else
        {
            authentication.AddCookie();
        }

        services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
        {
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/unauthorized";
            options.ExpireTimeSpan = TimeSpan.FromHours(1);
            options.SlidingExpiration = false;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Events.OnSigningIn = context =>
            {
                var identity = context.Principal?.Identity as ClaimsIdentity
                    ?? throw new InvalidOperationException("The authenticated session requires a claims identity.");
                foreach (var claim in identity.FindAll(SessionExpiresClaim).ToArray())
                    identity.RemoveClaim(claim);
                var expires = DateTimeOffset.UtcNow.Add(options.ExpireTimeSpan);
                context.Properties.ExpiresUtc = expires;
                identity.AddClaim(new Claim(SessionExpiresClaim,
                    expires.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = context =>
            {
                if (!IsSessionActive(context.Principal, configuration, DateTimeOffset.UtcNow))
                {
                    context.RejectPrincipal();
                }
                return Task.CompletedTask;
            };
        });

        services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters.NameClaimType = "name";
            options.TokenValidationParameters.RoleClaimType = "roles";
            options.TokenValidationParameters.ValidateIssuerSigningKey = true;
            // A fixed tenant uses the framework's issuer validation against tenant-specific discovery.
            options.TokenValidationParameters.IssuerValidator = null;
            options.TokenValidationParameters.ValidIssuer =
                $"https://login.microsoftonline.com/{tenantId}/v2.0";
            var redirecting = options.Events.OnRedirectToIdentityProvider;
            options.Events.OnRedirectToIdentityProvider = async context =>
            {
                await redirecting(context);
                if (context.Properties.Items.TryGetValue(UiLocalesProperty, out var culture) &&
                    culture is "pl" or "en" or "uk")
                {
                    context.ProtocolMessage.UiLocales = culture;
                }
            };
            var previous = options.Events.OnTokenValidated;
            options.Events.OnTokenValidated = async context =>
            {
                await previous(context);
                if (context.Result is null && !IsMember(context.Principal, configuration["AzureAd:TenantId"]))
                {
                    context.Fail("The account must be a member of the configured tenant.");
                }
            };
        });
    }

    public static bool IsConfigured(IConfiguration configuration) =>
        Guid.TryParse(configuration["AzureAd:TenantId"], out var tenant) && tenant != Guid.Empty &&
        Guid.TryParse(configuration["AzureAd:ClientId"], out var client) && client != Guid.Empty &&
        !string.IsNullOrWhiteSpace(configuration["AzureAd:ClientSecret"]);

    internal static bool IsMember(ClaimsPrincipal? principal, string? configuredTenant)
    {
        if (principal is null || !Guid.TryParse(configuredTenant, out var tenant) || tenant == Guid.Empty)
        {
            return false;
        }

        var tenants = principal.FindAll("tid").ToArray();
        var accounts = principal.FindAll("acct").ToArray();
        return tenants.Length == 1 && Guid.TryParse(tenants[0].Value, out var tokenTenant) &&
            tokenTenant == tenant && accounts.Length == 1 && accounts[0].Value == "0";
    }

    internal static bool IsSessionActive(ClaimsPrincipal? principal, IConfiguration configuration, DateTimeOffset now)
    {
        var expiry = principal?.FindAll(SessionExpiresClaim).ToArray();
        return principal?.Identity?.IsAuthenticated == true && IsConfigured(configuration) &&
            IsMember(principal, configuration["AzureAd:TenantId"]) && expiry is { Length: 1 } &&
            long.TryParse(expiry[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) &&
            seconds > now.ToUnixTimeSeconds();
    }
}
