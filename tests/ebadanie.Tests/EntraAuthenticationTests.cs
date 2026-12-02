using System.Security.Claims;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ebadanie.Tests;

public sealed class EntraAuthenticationTests
{
    private const string TenantId = "11111111-1111-1111-1111-111111111111";
    private const string ClientId = "22222222-2222-2222-2222-222222222222";

    [Theory]
    [InlineData("0", TenantId, true)]
    [InlineData("1", TenantId, false)]
    [InlineData(null, TenantId, false)]
    [InlineData("0", "33333333-3333-3333-3333-333333333333", false)]
    public void OnlyTenantMembersAreAccepted(string? accountType, string tenant, bool expected)
    {
        var claims = new List<Claim> { new("tid", tenant) };
        if (accountType is not null)
            claims.Add(new Claim("acct", accountType));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        Assert.Equal(expected, EntraAuthentication.IsMember(principal, TenantId));
    }

    [Fact]
    public void AmbiguousAccountTypeIsRejected()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("tid", TenantId), new Claim("acct", "0"), new Claim("acct", "1")], "test"));
        Assert.False(EntraAuthentication.IsMember(principal, TenantId));
    }

    [Fact]
    public void SessionRevalidationRejectsExpiredOrMissingExpiry()
    {
        var configuration = Configuration(TenantId, ClientId, "test-secret");
        var now = DateTimeOffset.FromUnixTimeSeconds(2_000_000_000);
        var identity = new ClaimsIdentity([new Claim("tid", TenantId), new Claim("acct", "0")], "test");
        var principal = new ClaimsPrincipal(identity);
        Assert.False(EntraAuthentication.IsSessionActive(principal, configuration, now));
        identity.AddClaim(new Claim("urn:ebadanie:session-expires", "2000000001"));
        Assert.True(EntraAuthentication.IsSessionActive(principal, configuration, now));
        Assert.False(EntraAuthentication.IsSessionActive(principal, configuration, now.AddSeconds(1)));
    }

    [Fact]
    public void IncompleteOrMultitenantConfigurationCannotEnableSignIn()
    {
        Assert.False(EntraAuthentication.IsConfigured(Configuration(null, ClientId, "test-secret")));
        Assert.False(EntraAuthentication.IsConfigured(Configuration("organizations", ClientId, "test-secret")));
        Assert.False(EntraAuthentication.IsConfigured(Configuration(TenantId, ClientId, null)));
        Assert.True(EntraAuthentication.IsConfigured(Configuration(TenantId, ClientId, "test-secret")));
    }

    [Fact]
    public void IdentityConfigurationUsesCookieForSessionAndAppRolesFromIdToken()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = Configuration(TenantId, ClientId, "test-secret");
        services.AddSingleton(configuration);
        services.AddEntraAuthentication(configuration);
        using var provider = services.BuildServiceProvider();

        var auth = provider.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        var oidc = provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);

        Assert.Equal(CookieAuthenticationDefaults.AuthenticationScheme, auth.DefaultScheme);
        Assert.Equal(OpenIdConnectDefaults.AuthenticationScheme, auth.DefaultChallengeScheme);
        Assert.NotNull(oidc.Authority);
        Assert.Equal("https://login.microsoftonline.com/11111111-1111-1111-1111-111111111111/v2.0", oidc.Authority.TrimEnd('/'));
        Assert.Equal(ClientId, oidc.ClientId);
        Assert.Equal("code", oidc.ResponseType);
        Assert.True(oidc.UsePkce);
        Assert.False(oidc.SaveTokens);
        Assert.False(oidc.MapInboundClaims);
        Assert.True(oidc.TokenValidationParameters.ValidateIssuer);
        Assert.True(oidc.TokenValidationParameters.ValidateAudience);
        Assert.True(oidc.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.Equal($"https://login.microsoftonline.com/{TenantId}/v2.0", oidc.TokenValidationParameters.ValidIssuer);
        Assert.Equal("roles", oidc.TokenValidationParameters.RoleClaimType);
        Assert.Equal(TimeSpan.FromHours(1), cookie.ExpireTimeSpan);
        Assert.False(cookie.SlidingExpiration);
        Assert.DoesNotContain(oidc.Scope, scope => scope.Contains("graph", StringComparison.OrdinalIgnoreCase));
    }

    private static IConfiguration Configuration(string? tenant, string? client, string? secret) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureAd:TenantId"] = tenant,
            ["AzureAd:ClientId"] = client,
            ["AzureAd:ClientSecret"] = secret
        }).Build();
}
