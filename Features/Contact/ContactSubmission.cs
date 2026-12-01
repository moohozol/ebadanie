using System.Net.Mail;

namespace MindColors.Features.Contact;

public sealed class ContactSubmission
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Message { get; set; } = "";
    public string Website { get; set; } = "";

    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 100 || Name.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(Email) || Email.Length > 254 || Email.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(Message) || Message.Length > 4000)
        {
            return false;
        }

        return MailAddress.TryCreate(Email, out var address) &&
            string.Equals(address.Address, Email, StringComparison.OrdinalIgnoreCase);
    }
}
