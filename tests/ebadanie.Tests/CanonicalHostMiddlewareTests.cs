using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ebadanie.Tests;

public sealed class CanonicalHostMiddlewareTests
{
    [Theory]
    [InlineData("GET", "https://www.ebadanie.com/mindcolors/report?x=1", "https://ebadanie.com/mindcolors/report?x=1")]
    [InlineData("POST", "https://www.ebadanie.com/Account/Logout?x=1", "https://ebadanie.com/Account/Logout?x=1")]
    [InlineData("GET", "https://WWW.EBADANIE.COM/a%20b?next=https%3A%2F%2Fevil.test", "https://ebadanie.com/a%20b?next=https%3A%2F%2Fevil.test")]
    [InlineData("GET", "https://www.ebadanie.com/login", "https://ebadanie.com/login")]
    public async Task AnonymousWwwRedirectsWithoutChangingMethodOrDestination(string method, string url, string expected)
    {
        await using var app = await StartApp();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        using var response = await app.GetTestClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("no-referrer", response.Headers.GetValues("Referrer-Policy"));
    }

    [Theory]
    [InlineData("https://ebadanie.com/path")]
    [InlineData("https://localhost/path")]
    [InlineData("https://ebadanie-gmhzbhdkambfg5a9.polandcentral-01.azurewebsites.net/path")]
    [InlineData("https://www.ebadanie.com.evil.test/path")]
    public async Task OtherHostsAreNotRedirected(string url)
    {
        await using var app = await StartApp();
        using var response = await app.GetTestClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/mindcolors/report")]
    [InlineData("/Account/Logout")]
    public async Task ExistingAuthenticatedWwwSessionCanFinish(string path)
    {
        await using var app = await StartApp();
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.ebadanie.com" + path);
        request.Headers.Add("X-Test-Authenticated", "true");
        using var response = await app.GetTestClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/Account/Login")]
    public async Task ExistingWwwSessionCannotStartAnotherWwwLogin(string path)
    {
        await using var app = await StartApp();
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.ebadanie.com" + path);
        request.Headers.Add("X-Test-Authenticated", "true");
        using var response = await app.GetTestClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("ebadanie.com", response.Headers.Location?.Host);
    }

    private static async Task<WebApplication> StartApp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestHandler>("test", _ => { });
        var app = builder.Build();
        app.UseAuthentication();
        app.UseMiddleware<CanonicalHostMiddleware>();
        app.Run(context => context.Response.WriteAsync("ok"));
        await app.StartAsync();
        return app;
    }

    private sealed class TestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
                return Task.FromResult(AuthenticateResult.NoResult());
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "test")], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
