using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using AboutPage = Ebadanie.Components.Pages.About;

namespace Ebadanie.Tests;

public sealed class AboutPageTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task AboutPageRendersHeroTeamPetsAndCallToAction(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<AboutPage>()).ToHtmlString());

            Assert.Contains("class=\"app-page about-page\"", html);
            Assert.Contains("class=\"app-page-hero about-hero\"", html);
            Assert.Equal(4, html.Split("class=\"about-person-card").Length - 1);
            Assert.Contains("class=\"about-pets", html);
            Assert.Contains("href=\"mindcolors/introduction\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void AboutRouteIsPublic()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(AboutPage), typeof(AllowAnonymousAttribute)));
    }
}
