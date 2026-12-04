using Microsoft.Extensions.Hosting;

namespace Ebadanie.Features.MindColors;

internal static class InvitationLink
{
    internal static Uri Create(Uri navigationBaseUri, IHostEnvironment environment, string token)
    {
        var baseUri = environment.IsDevelopment() &&
            string.Equals(navigationBaseUri.Host, "localhost", StringComparison.OrdinalIgnoreCase) &&
            (navigationBaseUri.Scheme == Uri.UriSchemeHttp || navigationBaseUri.Scheme == Uri.UriSchemeHttps)
            ? navigationBaseUri
            : new Uri("https://ebadanie.com/");

        return new Uri(new Uri(baseUri, "mindcolors/invitation"), "#invitation=" + token);
    }
}
