using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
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
        Assert.Equal(scenario == "open-redirect" ? "/" : "/whoami", response.Headers.Location?.OriginalString);
        Assert.NotEmpty(sessionCookie);
        using var who = new HttpRequestMessage(HttpMethod.Get, "/whoami");
        who.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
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

    private static string CookieHeader(HttpResponseMessage response, string? prefix)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
            return "";
        return string.Join("; ", headers.Select(value => value.Split(';')[0])
            .Where(value => prefix is null || value.StartsWith(prefix, StringComparison.Ordinal)));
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
