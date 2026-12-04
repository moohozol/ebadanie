using System.Net;
using Ebadanie.Features.Contact;
using Ebadanie.Features.MindColors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using MimeKit;
using Xunit;

namespace Ebadanie.Tests;

public sealed class InvitationLinkTests
{
    [Theory]
    [InlineData("Production", "https://app.azurewebsites.net/", null, true, "https://ebadanie.com/mindcolors/invitation#invitation=abc")]
    [InlineData("Production", "https://attacker.example/", "evil.example", true, "https://ebadanie.com/mindcolors/invitation#invitation=abc")]
    [InlineData("Production", "https://localhost:5001/", "evil.example", false, "https://ebadanie.com/mindcolors/invitation#invitation=abc")]
    [InlineData("Development", "http://localhost:5000/", null, true, "http://localhost:5000/mindcolors/invitation#invitation=abc")]
    [InlineData("Development", "https://localhost:5001/", "evil.example", false, "https://localhost:5001/mindcolors/invitation#invitation=abc")]
    [InlineData("Development", "https://app.azurewebsites.net/", null, true, "https://ebadanie.com/mindcolors/invitation#invitation=abc")]
    public async Task OutgoingMailUsesSafeInvitationHost(
        string environment, string requestUrl, string? forwardedHost, bool trustedProxy, string expected)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Services.AddLocalization();
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(trustedProxy ? "127.0.0.1" : "192.0.2.1");
            return next(context);
        });
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedProto
        };
        options.KnownProxies.Clear();
        options.KnownProxies.Add(IPAddress.Loopback);
        app.UseForwardedHeaders(options);
        var transport = new CaptureTransport();
        app.Run(async context =>
        {
            var baseUri = new Uri($"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}/");
            var link = InvitationLink.Create(baseUri, app.Environment, "abc");
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ContactSmtp:Mailbox"] = "sender@example.test"
            }).Build();
            var sender = new InvitationMailSender(configuration, new TestTokenProvider(), transport,
                context.RequestServices.GetRequiredService<IStringLocalizer<LocalizationResource>>());
            await sender.SendAsync("person@example.test", link, context.RequestAborted);
            await context.Response.WriteAsync("ok");
        });
        await app.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        if (forwardedHost is not null)
        {
            request.Headers.Add("X-Forwarded-Host", forwardedHost);
            request.Headers.Add("X-Forwarded-Proto", "https");
        }
        using var response = await app.GetTestClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expected, Assert.IsType<MimeMessage>(transport.Message).TextBody);
    }

    private sealed class TestTokenProvider : IContactTokenProvider
    {
        public Task<string> GetTokenAsync(CancellationToken cancellationToken) => Task.FromResult("token");
    }

    private sealed class CaptureTransport : IContactSmtpTransport
    {
        public MimeMessage? Message { get; private set; }
        public Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken)
        {
            Message = message;
            return Task.CompletedTask;
        }
    }
}
