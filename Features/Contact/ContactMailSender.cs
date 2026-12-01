using System.Net.Mail;
using System.Net.Sockets;
using Azure;
using Azure.Core;
using Azure.Identity;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace MindColors.Features.Contact;

public interface IContactMailSender
{
    Task SendAsync(ContactSubmission submission, CancellationToken cancellationToken);
}

public interface IContactTokenProvider
{
    Task<string> GetTokenAsync(CancellationToken cancellationToken);
}

public interface IContactSmtpTransport
{
    Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken);
}

public sealed class ContactTokenProvider(IConfiguration configuration) : IContactTokenProvider
{
    private static readonly TokenRequestContext ExchangeScope = new(["https://outlook.office365.com/.default"]);
    private static readonly TokenRequestContext AssertionScope = new(["api://AzureADTokenExchange/.default"]);
    private readonly Lazy<ClientAssertionCredential> credential = new(() =>
    {
        var tenantId = configuration["ContactSmtp:TenantId"];
        var clientId = configuration["ContactSmtp:ClientId"];
        var identityId = configuration["ContactSmtp:ManagedIdentityClientId"];
        if (!Guid.TryParse(tenantId, out _) || !Guid.TryParse(clientId, out _) || !Guid.TryParse(identityId, out _))
        {
            throw new InvalidOperationException("Contact OAuth configuration is incomplete or invalid.");
        }

        var managedIdentity = new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(identityId));
        return new ClientAssertionCredential(tenantId, clientId, async cancellationToken =>
            (await managedIdentity.GetTokenAsync(AssertionScope, cancellationToken)).Token);
    });

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken) =>
        (await credential.Value.GetTokenAsync(ExchangeScope, cancellationToken)).Token;
}

public sealed class ContactSmtpTransport : IContactSmtpTransport
{
    private readonly string host;
    private readonly int port;

    public ContactSmtpTransport() : this("smtp.office365.com", 587) { }

    internal ContactSmtpTransport(string host, int port)
    {
        this.host = host;
        this.port = port;
    }

    public async Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken)
    {
        using var client = new MailKit.Net.Smtp.SmtpClient();
        await client.ConnectAsync(host, port, SecureSocketOptions.StartTls, cancellationToken);
        await client.AuthenticateAsync(new SaslMechanismOAuth2(mailbox, token), cancellationToken);
        await client.SendAsync(message, cancellationToken);
    }
}

public sealed class ContactMailSender(
    IConfiguration configuration,
    IContactTokenProvider tokens,
    IContactSmtpTransport transport) : IContactMailSender
{
    public async Task SendAsync(ContactSubmission submission, CancellationToken cancellationToken)
    {
        var mailbox = configuration["ContactSmtp:Mailbox"];
        if (string.IsNullOrWhiteSpace(mailbox) || mailbox.Length > 254 || mailbox.Any(char.IsControl) ||
            !MailAddress.TryCreate(mailbox, out var from) ||
            !string.Equals(from.Address, mailbox, StringComparison.OrdinalIgnoreCase) || !submission.IsValid())
        {
            throw new InvalidOperationException("Contact email configuration or submission is invalid.");
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("", mailbox));
        message.To.Add(new MailboxAddress("", "pomoc@terapeutycznesos.pl"));
        message.ReplyTo.Add(new MailboxAddress("", submission.Email));
        message.Subject = "Wiadomość z formularza kontaktowego";
        message.Body = new TextPart("plain")
        {
            Text = $"Imię: {submission.Name}\nE-mail: {submission.Email}\n\n{submission.Message}"
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var token = await tokens.GetTokenAsync(timeout.Token);
            await transport.SendAsync(message, mailbox, token, timeout.Token);
        }
        catch (Exception exception) when (exception is AuthenticationFailedException or RequestFailedException or
            MailKit.Security.AuthenticationException or SmtpCommandException or SmtpProtocolException or
            ServiceNotConnectedException or ServiceNotAuthenticatedException or SocketException or
            SslHandshakeException or System.Security.Authentication.AuthenticationException or IOException or
            TimeoutException or OperationCanceledException or NotSupportedException)
        {
            throw new ContactDeliveryException();
        }
    }
}

public sealed class ContactDeliveryException : Exception;
