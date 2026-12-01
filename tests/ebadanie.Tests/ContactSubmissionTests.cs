using System.Net;
using System.Net.Sockets;
using System.Text;
using Azure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MindColors.Features.Contact;
using MimeKit;
using Xunit;

namespace MindColors.Tests;

public sealed class ContactSubmissionTests
{
    [Theory]
    [InlineData("", "person@example.com", "Hello")]
    [InlineData("Name", "invalid", "Hello")]
    [InlineData("Name", "person@example.com\r\nBcc: other@example.com", "Hello")]
    [InlineData("Name\r\nBcc: other@example.com", "person@example.com", "Hello")]
    [InlineData("Name", "person@example.com", "")]
    public void InvalidInputIsRejected(string name, string email, string message)
    {
        Assert.False(new ContactSubmission { Name = name, Email = email, Message = message }.IsValid());
    }

    [Fact]
    public void FieldLengthLimitsAreEnforcedOnServer()
    {
        var submission = ValidSubmission();
        submission.Name = new string('a', 101);
        Assert.False(submission.IsValid());
        submission = ValidSubmission();
        submission.Email = new string('a', 250) + "@example.com";
        Assert.False(submission.IsValid());
        submission = ValidSubmission();
        submission.Message = new string('a', 4001);
        Assert.False(submission.IsValid());
    }

    [Fact]
    public async Task ValidSubmissionIsSentAndReturnsSuccess()
    {
        var sender = new FakeSender();
        using var limiter = new ContactRateLimiter();
        var controller = CreateController(sender, limiter);
        var submission = ValidSubmission();

        var result = Assert.IsType<LocalRedirectResult>(await controller.Send(submission, CancellationToken.None));

        Assert.Equal("/contact?result=sent", result.Url);
        Assert.Same(submission, sender.Submission);
    }

    [Fact]
    public async Task InvalidAndHoneypotSubmissionsAreNotSent()
    {
        var sender = new FakeSender();
        using var limiter = new ContactRateLimiter();
        var controller = CreateController(sender, limiter);
        var invalid = ValidSubmission();
        invalid.Email = "bad";
        var spam = ValidSubmission();
        spam.Website = "https://spam.example";

        Assert.Equal("/contact?result=invalid", Assert.IsType<LocalRedirectResult>(await controller.Send(invalid, CancellationToken.None)).Url);
        Assert.Equal("/contact?result=sent", Assert.IsType<LocalRedirectResult>(await controller.Send(spam, CancellationToken.None)).Url);
        Assert.Null(sender.Submission);
    }

    [Fact]
    public async Task DeliveryFailureIsReportedWithoutLoggingExceptionOrMessage()
    {
        var sender = new FakeSender { Failure = new ContactDeliveryException() };
        var logger = new RecordingLogger();
        using var limiter = new ContactRateLimiter();
        var controller = CreateController(sender, limiter, logger);

        var result = Assert.IsType<LocalRedirectResult>(await controller.Send(ValidSubmission(), CancellationToken.None));

        Assert.Equal("/contact?result=failed", result.Url);
        Assert.Equal("Contact email delivery failed.", logger.Message);
        Assert.Null(logger.Exception);
    }

    [Fact]
    public async Task AttemptsAreLimitedPerAddressAndGlobally()
    {
        var sender = new FakeSender();
        using var limiter = new ContactRateLimiter();
        var controller = CreateController(sender, limiter);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("/contact?result=sent", Assert.IsType<LocalRedirectResult>(await controller.Send(ValidSubmission(), CancellationToken.None)).Url);
        }
        Assert.Equal("/contact?result=limited", Assert.IsType<LocalRedirectResult>(await controller.Send(ValidSubmission(), CancellationToken.None)).Url);

        using var globalLimiter = new ContactRateLimiter();
        for (var i = 0; i < 30; i++)
        {
            Assert.True(globalLimiter.TryAcquire($"client-{i}"));
        }
        Assert.False(globalLimiter.TryAcquire("another-client"));
    }

    [Fact]
    public async Task MissingSmtpConfigurationFailsRatherThanReportingSuccess()
    {
        var configuration = new ConfigurationBuilder().Build();
        var sender = new ContactMailSender(configuration, new FakeTokenProvider(), new FakeTransport());
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(ValidSubmission(), CancellationToken.None));
    }

    [Fact]
    public async Task SenderUsesMailboxAsSenderAndAuthenticatesWithToken()
    {
        var transport = new FakeTransport();
        var sender = new ContactMailSender(ConfiguredMailbox(), new FakeTokenProvider(), transport);
        await sender.SendAsync(ValidSubmission(), CancellationToken.None);

        Assert.Equal("pomoc@ebadanie.com", transport.Mailbox);
        Assert.Equal("test-token", transport.Token);
        Assert.Equal("pomoc@ebadanie.com", Assert.Single(transport.Message!.From.Mailboxes).Address);
        Assert.Equal("pomoc@terapeutycznesos.pl", Assert.Single(transport.Message.To.Mailboxes).Address);
        Assert.Equal("person@example.com", Assert.Single(transport.Message.ReplyTo.Mailboxes).Address);
        Assert.Contains("Hello", transport.Message.TextBody);
    }

    [Fact]
    public async Task TokenAndSmtpFailuresDoNotExposeTheirDetails()
    {
        var tokens = new FakeTokenProvider { Failure = new AuthenticationFailedException("sensitive token details") };
        var transport = new FakeTransport();
        var sender = new ContactMailSender(ConfiguredMailbox(), tokens, transport);
        var tokenFailure = await Assert.ThrowsAsync<ContactDeliveryException>(() => sender.SendAsync(ValidSubmission(), CancellationToken.None));
        Assert.DoesNotContain("sensitive", tokenFailure.ToString());
        Assert.Null(transport.Message);

        tokens = new FakeTokenProvider();
        transport = new FakeTransport { Failure = new MailKit.Security.AuthenticationException("sensitive SMTP details") };
        sender = new ContactMailSender(ConfiguredMailbox(), tokens, transport);
        var smtpFailure = await Assert.ThrowsAsync<ContactDeliveryException>(() => sender.SendAsync(ValidSubmission(), CancellationToken.None));
        Assert.DoesNotContain("sensitive", smtpFailure.ToString());
    }

    [Fact]
    public async Task MissingOAuthConfigurationFailsWithoutFallback()
    {
        var provider = new ContactTokenProvider(new ConfigurationBuilder().Build());
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetTokenAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SmtpWithoutStartTlsIsRejectedBeforeTokenIsSent()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var commands = new List<string>();
        var server = Task.Run(async () =>
        {
            using var connection = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 localhost ESMTP");
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                commands.Add(line);
                await writer.WriteLineAsync("250 localhost");
            }
        }, timeout.Token);

        var transport = new ContactSmtpTransport("127.0.0.1", port);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            transport.SendAsync(new MimeMessage(), "sender@example.com", "test-token", timeout.Token));
        await server.WaitAsync(timeout.Token);
        Assert.Contains(commands, command => command.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command.StartsWith("AUTH", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command.Contains("test-token", StringComparison.Ordinal));
    }

    private static IConfiguration ConfiguredMailbox() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["ContactSmtp:Mailbox"] = "pomoc@ebadanie.com" })
        .Build();

    private static ContactSubmission ValidSubmission() => new()
    {
        Name = "Alex",
        Email = "person@example.com",
        Message = "Hello"
    };

    private static ContactController CreateController(FakeSender sender, ContactRateLimiter limiter, ILogger<ContactController>? logger = null)
    {
        var controller = new ContactController(sender, limiter, logger ?? new RecordingLogger());
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
        return controller;
    }

    private sealed class FakeSender : IContactMailSender
    {
        public ContactSubmission? Submission { get; private set; }
        public Exception? Failure { get; init; }

        public Task SendAsync(ContactSubmission submission, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }
            Submission = submission;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeTokenProvider : IContactTokenProvider
    {
        public Exception? Failure { get; init; }
        public Task<string> GetTokenAsync(CancellationToken cancellationToken) =>
            Failure is null ? Task.FromResult("test-token") : Task.FromException<string>(Failure);
    }

    private sealed class FakeTransport : IContactSmtpTransport
    {
        public MimeMessage? Message { get; private set; }
        public string? Mailbox { get; private set; }
        public string? Token { get; private set; }
        public Exception? Failure { get; init; }
        public Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }
            Message = message;
            Mailbox = mailbox;
            Token = token;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLogger : ILogger<ContactController>
    {
        public string? Message { get; private set; }
        public Exception? Exception { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Message = formatter(state, exception);
            Exception = exception;
        }
    }
}
