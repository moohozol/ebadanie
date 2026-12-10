using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;
using ContactPage = Ebadanie.Components.Pages.Contact;

namespace Ebadanie.Tests;

public sealed class ContactPageTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task ContactPageRendersPubliclyWithContactLinks(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<ContactPage>()).ToHtmlString());

            Assert.Contains("class=\"app-page contact-page\"", html);
            Assert.Contains("class=\"app-page-hero contact-hero\"", html);
            Assert.Contains("action=\"contact/send\"", html);
            Assert.Contains("href=\"tel:+480577120900\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void ContactPageIsPublicAndHasItsOwnRoute()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(ContactPage), typeof(AllowAnonymousAttribute)));
        var route = Assert.IsType<RouteAttribute>(Attribute.GetCustomAttribute(typeof(ContactPage), typeof(RouteAttribute)));
        Assert.Equal("/contact", route.Template);
    }
}
