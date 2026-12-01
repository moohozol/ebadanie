using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MindColors.Features.Contact;

[AllowAnonymous]
public sealed class ContactController(
    IContactMailSender sender,
    ContactRateLimiter limiter,
    ILogger<ContactController> logger) : Controller
{
    [HttpPost("/contact/send")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(65536)]
    public async Task<IActionResult> Send([FromForm] ContactSubmission submission, CancellationToken cancellationToken)
    {
        var address = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!limiter.TryAcquire(address))
        {
            return LocalRedirect("/contact?result=limited");
        }

        if (!string.IsNullOrEmpty(submission.Website))
        {
            return LocalRedirect("/contact?result=sent");
        }

        if (!submission.IsValid())
        {
            return LocalRedirect("/contact?result=invalid");
        }

        try
        {
            await sender.SendAsync(submission, cancellationToken);
            return LocalRedirect("/contact?result=sent");
        }
        catch (Exception exception) when (exception is ContactDeliveryException or IOException or InvalidOperationException or OperationCanceledException or ArgumentException)
        {
            logger.LogWarning("Contact email delivery failed.");
            return LocalRedirect("/contact?result=failed");
        }
    }
}
