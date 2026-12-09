using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Ebadanie.Tests;

public sealed class EntraSignInFlowTests
{
    private const string Tenant = "11111111-1111-1111-1111-111111111111";
    private const string Client = "22222222-2222-2222-2222-222222222222";
    private const string Issuer = "https://login.microsoftonline.com/" + Tenant + "/v2.0";

    [Fact]
    public void LoginUrlPreservesTheCurrentLocalPage()
    {
        var navigation = new TestNavigationManager(
            "https://ebadanie.com/",
            "https://ebadanie.com/mindcolors/report/open?source=header#results");

        Assert.Equal(
            "/Account/Login?returnUrl=%2Fmindcolors%2Freport%2Fopen%3Fsource%3Dheader%23results&culture=pl",
            LoginNavigation.GetUrl(navigation, "pl"));
    }

    [Theory]
    [InlineData("member", true)]
    [InlineData("guest", false)]
    [InlineData("missing-account", false)]
    [InlineData("wrong-tenant", false)]
    [InlineData("wrong-audience", false)]
    [InlineData("wrong-issuer", false)]
    [InlineData("wrong-signature", false)]
    [InlineData("open-redirect", true)]
    public async Task OnlyValidMemberTokenCreatesSessionWithAppRoles(string scenario, bool accepted)
    {
        using var signingRsa = RSA.Create(2048);
        using var otherRsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(signingRsa) { KeyId = "test-key" };
        var tokenEndpoint = new FakeTokenEndpoint(scenario, signingKey, new RsaSecurityKey(otherRsa) { KeyId = "other-key" });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureAd:TenantId"] = Tenant,
            ["AzureAd:ClientId"] = Client,
            ["AzureAd:ClientSecret"] = "test-only-secret"
        }).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IConfiguration>(configuration);
        builder.Services.AddEntraAuthentication(configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AccountController).Assembly);
        builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.Configuration = new OpenIdConnectConfiguration
            {
                Issuer = Issuer,
                AuthorizationEndpoint = $"{Issuer}/authorize",
                TokenEndpoint = $"{Issuer}/token",
                EndSessionEndpoint = $"{Issuer}/logout"
            };
            options.Configuration.SigningKeys.Add(signingKey);
            options.Backchannel = new HttpClient(tokenEndpoint);
        });
        await using var app = builder.Build();
        app.UseExceptionHandler(error => error.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsync(context.Features.Get<IExceptionHandlerFeature>()?.Error.ToString() ?? "");
        }));
        app.UseRequestLocalization(options => options.AddSupportedCultures("pl", "en", "uk")
            .AddSupportedUICultures("pl", "en", "uk").SetDefaultCulture("pl"));
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapControllers();
        app.MapGet("/whoami", async context =>
            await context.Response.WriteAsync(context.User.Identity?.IsAuthenticated == true
                ? context.User.IsInRole("test-role") ? "member-with-role" : "member"
                : "anonymous"));
        app.MapGet("/csrf", async context =>
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            await context.Response.WriteAsync(antiforgery.GetAndStoreTokens(context).RequestToken!);
        });
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost/");
        var target = scenario == "open-redirect" ? "https://example.test/evil" : "/whoami";
        using var challenge = await client.GetAsync($"/Account/Login?returnUrl={Uri.EscapeDataString(target)}");
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var parameters = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        tokenEndpoint.Nonce = parameters["nonce"].ToString();
        Assert.NotEmpty(tokenEndpoint.Nonce);
        var state = parameters["state"].ToString();
        var correlationCookies = CookieHeader(challenge, null);
        using var callback = new HttpRequestMessage(HttpMethod.Get,
            $"/signin-oidc?code=test-code&state={Uri.EscapeDataString(state)}");
        callback.Headers.TryAddWithoutValidation("Cookie", correlationCookies);
        using var response = await client.SendAsync(callback);

        var sessionCookie = CookieHeader(response, ".AspNetCore.Cookies=");
        if (!accepted)
        {
            Assert.Empty(sessionCookie);
            return;
        }

        Assert.True(response.StatusCode == HttpStatusCode.Redirect, await response.Content.ReadAsStringAsync());
        var cultureRedirect = new Uri(client.BaseAddress!, response.Headers.Location!);
        Assert.Equal("/Culture/SetCulture", cultureRedirect.AbsolutePath);
        var restoreParameters = QueryHelpers.ParseQuery(cultureRedirect.Query);
        Assert.Equal("pl", restoreParameters["culture"].ToString());
        Assert.Equal(scenario == "open-redirect" ? "/" : "/whoami", restoreParameters["redirectUri"].ToString());
        Assert.NotEmpty(sessionCookie);
        using var restoreCulture = await client.GetAsync(cultureRedirect);
        Assert.Equal(HttpStatusCode.Redirect, restoreCulture.StatusCode);
        var cultureCookie = CookieHeader(restoreCulture, $"{CookieRequestCultureProvider.DefaultCookieName}=");
        Assert.NotEmpty(cultureCookie);
        using var who = new HttpRequestMessage(HttpMethod.Get, "/whoami");
        who.Headers.TryAddWithoutValidation("Cookie", $"{sessionCookie}; {cultureCookie}");
        using var whoResponse = await client.SendAsync(who);
        Assert.Equal("member-with-role", await whoResponse.Content.ReadAsStringAsync());

        foreach (var path in new[] { "/Account/Register", "/Account/ResetPassword", "/Account/CurrentUser",
                     "/odata/Identity/ApplicationUsers", "/odata/Identity/ApplicationRoles" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
            using var legacyResponse = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, legacyResponse.StatusCode);
        }

        using var noCsrf = new HttpRequestMessage(HttpMethod.Post, "/Account/Logout");
        noCsrf.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
        using var rejectedLogout = await client.SendAsync(noCsrf);
        Assert.True(rejectedLogout.StatusCode == HttpStatusCode.BadRequest, await rejectedLogout.Content.ReadAsStringAsync());

        using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, "/csrf");
        csrfRequest.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
        using var csrfResponse = await client.SendAsync(csrfRequest);
        var csrfToken = await csrfResponse.Content.ReadAsStringAsync();
        var csrfCookie = CookieHeader(csrfResponse, ".AspNetCore.Antiforgery.");
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/Account/Logout")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = csrfToken })
        };
        logout.Headers.TryAddWithoutValidation("Cookie", $"{sessionCookie}; {csrfCookie}");
        using var logoutResponse = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.Redirect, logoutResponse.StatusCode);
        Assert.Equal(".AspNetCore.Cookies=", CookieHeader(logoutResponse, ".AspNetCore.Cookies="));
        Assert.Equal("https://localhost/signout-callback-oidc",
            QueryHelpers.ParseQuery(logoutResponse.Headers.Location!.Query)["post_logout_redirect_uri"].ToString());
    }

    [Theory]
    [InlineData("pl", "en", "pl", false)]
    [InlineData("en", "pl", "en", false)]
    [InlineData("uk", "en", "uk", false)]
    [InlineData(null, "en", "en", false)]
    [InlineData(null, "fr", "pl", false)]
    [InlineData(null, null, "pl", false)]
    [InlineData("pl", "en", "pl", true)]
    public async Task LoginAndLogoutPreserveRequestLanguage(
        string? selectedLanguage, string? browserLanguage, string expectedLanguage, bool legacyWww)
    {
        using var signingRsa = RSA.Create(2048);
        using var otherRsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(signingRsa) { KeyId = "test-key" };
        var tokenEndpoint = new FakeTokenEndpoint("member", signingKey, new RsaSecurityKey(otherRsa));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureAd:TenantId"] = Tenant,
            ["AzureAd:ClientId"] = Client,
            ["AzureAd:ClientSecret"] = "test-only-secret"
        }).Build();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IConfiguration>(configuration);
        builder.Services.AddLocalization();
        builder.Services.AddEntraAuthentication(configuration);
        var clock = new TestClock();
        builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme,
            options => options.TimeProvider = clock);
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AccountController).Assembly);
        builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.Configuration = new OpenIdConnectConfiguration
            {
                Issuer = Issuer,
                AuthorizationEndpoint = $"{Issuer}/authorize",
                TokenEndpoint = $"{Issuer}/token",
                EndSessionEndpoint = $"{Issuer}/logout"
            };
            options.Configuration.SigningKeys.Add(signingKey);
            options.Backchannel = new HttpClient(tokenEndpoint);
        });

        await using var app = builder.Build();
        app.UseRequestLocalization(options => options.AddSupportedCultures("pl", "en", "uk")
            .AddSupportedUICultures("pl", "en", "uk").SetDefaultCulture("pl"));
        app.UseAuthentication();
        var redirectEnabled = !legacyWww;
        app.UseWhen(_ => redirectEnabled, branch => branch.UseMiddleware<CanonicalHostMiddleware>());
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapControllers();
        app.MapGet("/whoami", async context => await context.Response.WriteAsync(
            $"{CultureInfo.CurrentUICulture.Name}:{context.User.Identity?.IsAuthenticated == true}"));
        app.MapGet("/csrf", async context => await context.Response.WriteAsync(
            context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context).RequestToken!));
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri(legacyWww ? "https://www.ebadanie.com/" : "https://ebadanie.com/");
        var cultureCookie = "";

        async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string cookies, HttpContent? content = null)
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            if (!string.IsNullOrEmpty(cookies))
                request.Headers.TryAddWithoutValidation("Cookie", cookies);
            if (browserLanguage is not null)
                request.Headers.TryAddWithoutValidation("Accept-Language", browserLanguage);
            return await client.SendAsync(request);
        }

        if (selectedLanguage is not null)
        {
            using var setCulture = await SendAsync(HttpMethod.Get,
                $"/Culture/SetCulture?culture={Uri.EscapeDataString(selectedLanguage)}&redirectUri=%2Fwhoami", "");
            Assert.Equal(HttpStatusCode.Redirect, setCulture.StatusCode);
            var cultureSetCookie = Assert.Single(setCulture.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith($"{CookieRequestCultureProvider.DefaultCookieName}=", StringComparison.Ordinal));
            Assert.Contains("path=/", cultureSetCookie, StringComparison.OrdinalIgnoreCase);
            cultureCookie = CookieHeader(setCulture, $"{CookieRequestCultureProvider.DefaultCookieName}=");
        }

        using var before = await SendAsync(HttpMethod.Get, "/whoami", cultureCookie);
        Assert.Equal($"{expectedLanguage}:False", await before.Content.ReadAsStringAsync());
        using var challenge = await SendAsync(HttpMethod.Get,
            $"/Account/Login?returnUrl=%2Fwhoami&culture={expectedLanguage}", cultureCookie);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var parameters = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        Assert.Equal("form_post", parameters["response_mode"].ToString());
        Assert.Equal(expectedLanguage, parameters["ui_locales"].ToString());
        tokenEndpoint.Nonce = parameters["nonce"].ToString();
        var correlationCookies = CookieHeader(challenge, null);
        redirectEnabled = true;

        using var callback = await SendAsync(HttpMethod.Post, "/signin-oidc", correlationCookies,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = "test-code",
                ["state"] = parameters["state"].ToString()
            }));
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var cultureRedirect = new Uri(client.BaseAddress!, callback.Headers.Location!);
        Assert.Equal("/Culture/SetCulture", cultureRedirect.AbsolutePath);
        var restoreParameters = QueryHelpers.ParseQuery(cultureRedirect.Query);
        Assert.Equal(expectedLanguage, restoreParameters["culture"].ToString());
        Assert.Equal("/whoami", restoreParameters["redirectUri"].ToString());
        var sessionCookie = CookieHeader(callback, ".AspNetCore.Cookies=");
        Assert.NotEmpty(sessionCookie);

        using var restoreCulture = await SendAsync(HttpMethod.Get, cultureRedirect.PathAndQuery, sessionCookie);
        Assert.Equal(HttpStatusCode.Redirect, restoreCulture.StatusCode);
        Assert.Equal("/whoami", restoreCulture.Headers.Location?.OriginalString);
        cultureCookie = CookieHeader(restoreCulture, $"{CookieRequestCultureProvider.DefaultCookieName}=");
        Assert.NotEmpty(cultureCookie);
        using var afterLogin = await SendAsync(HttpMethod.Get, "/whoami", $"{cultureCookie}; {sessionCookie}");
        Assert.Equal($"{expectedLanguage}:True", await afterLogin.Content.ReadAsStringAsync());

        using var csrfResponse = await SendAsync(HttpMethod.Get, "/csrf", $"{cultureCookie}; {sessionCookie}");
        var csrfToken = await csrfResponse.Content.ReadAsStringAsync();
        var csrfCookie = CookieHeader(csrfResponse, ".AspNetCore.Antiforgery.");
        using var logout = await SendAsync(HttpMethod.Post, "/Account/Logout",
            $"{cultureCookie}; {sessionCookie}; {csrfCookie}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = csrfToken }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        var logoutState = QueryHelpers.ParseQuery(logout.Headers.Location!.Query)["state"].ToString();
        using var logoutCallback = await SendAsync(HttpMethod.Get,
            $"/signout-callback-oidc?state={Uri.EscapeDataString(logoutState)}", cultureCookie);
        Assert.Equal(HttpStatusCode.Redirect, logoutCallback.StatusCode);
        if (legacyWww)
        {
            using var forged = await SendAsync(HttpMethod.Get, "/whoami", ".AspNetCore.Cookies=invalid");
            Assert.Equal(HttpStatusCode.TemporaryRedirect, forged.StatusCode);
            using var afterLogout = await SendAsync(HttpMethod.Get, "/", cultureCookie);
            Assert.Equal(HttpStatusCode.TemporaryRedirect, afterLogout.StatusCode);
            Assert.Equal("https://ebadanie.com/", afterLogout.Headers.Location?.OriginalString);
            clock.Now = DateTimeOffset.UtcNow.AddHours(2);
            using var expired = await SendAsync(HttpMethod.Get, "/whoami", sessionCookie);
            Assert.Equal(HttpStatusCode.TemporaryRedirect, expired.StatusCode);
        }
        else
        {
            using var afterLogout = await SendAsync(HttpMethod.Get, "/whoami", cultureCookie);
            Assert.Equal($"{expectedLanguage}:False", await afterLogout.Content.ReadAsStringAsync());
        }
    }

    private static string CookieHeader(HttpResponseMessage response, string? prefix)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
            return "";
        return string.Join("; ", headers.Select(value => value.Split(';')[0])
            .Where(value => prefix is null || value.StartsWith(prefix, StringComparison.Ordinal)));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string baseUri, string uri) => Initialize(baseUri, uri);
    }

    private sealed class FakeTokenEndpoint(string scenario, SecurityKey signingKey, SecurityKey otherKey) : HttpMessageHandler
    {
        public string Nonce { get; set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var claims = new List<Claim>
            {
                new("sub", "test-user"),
                new("tid", scenario == "wrong-tenant" ? "33333333-3333-3333-3333-333333333333" : Tenant),
                new("nonce", Nonce),
                new("roles", "test-role"),
                new("name", "Test User"),
                new("locale", "en-US"),
                new("iat", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
            };
            if (scenario != "missing-account")
                claims.Add(new Claim("acct", scenario == "guest" ? "1" : "0"));

            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(
                issuer: scenario == "wrong-issuer" ? "https://example.test/other/v2.0" : Issuer,
                audience: scenario == "wrong-audience" ? "33333333-3333-3333-3333-333333333333" : Client,
                claims: claims,
                notBefore: now.AddMinutes(-1),
                expires: now.AddMinutes(10),
                signingCredentials: new SigningCredentials(scenario == "wrong-signature" ? otherKey : signingKey, SecurityAlgorithms.RsaSha256));
            var json = JsonSerializer.Serialize(new
            {
                token_type = "Bearer",
                access_token = "test-access-token",
                expires_in = 600,
                id_token = new JwtSecurityTokenHandler().WriteToken(token)
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
