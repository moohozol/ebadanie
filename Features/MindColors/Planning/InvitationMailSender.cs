#nullable enable
using System.Net.Mail;
using Ebadanie.Features.Contact;
using Microsoft.Extensions.Localization;
using MimeKit;

namespace Ebadanie.Features.MindColors;

public interface IInvitationMailSender
{
    Task SendAsync(string email, Uri link, CancellationToken cancellationToken);
}

public sealed class InvitationMailSender(
    IConfiguration configuration,
    IContactTokenProvider tokens,
    IContactSmtpTransport transport,
    IStringLocalizer<LocalizationResource> localizer) : IInvitationMailSender
{
    public async Task SendAsync(string email, Uri link, CancellationToken cancellationToken)
    {
        var mailbox = configuration["ContactSmtp:Mailbox"];
        if (string.IsNullOrWhiteSpace(mailbox) || mailbox.Length > 254 || mailbox.Any(char.IsControl) ||
            !MailAddress.TryCreate(mailbox, out var from) ||
            !string.Equals(from.Address, mailbox, StringComparison.OrdinalIgnoreCase) ||
            email.Length > 254 || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var recipient) ||
            !string.Equals(recipient.Address, email, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invitation email configuration or recipient is invalid.");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("", mailbox));
        message.To.Add(new MailboxAddress("", email));
        message.Subject = localizer["InvitationMailSubject"];
        message.Body = new TextPart("plain")
        {
            Text = localizer["InvitationMailBody", link.AbsoluteUri]
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = await tokens.GetTokenAsync(timeout.Token);
        await transport.SendAsync(message, mailbox, token, timeout.Token);
    }
}
