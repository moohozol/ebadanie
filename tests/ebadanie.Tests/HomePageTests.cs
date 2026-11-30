using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using HomePage = MindColors.Components.Pages.Index;

namespace MindColors.Tests;

public sealed class HomePageTests
{
    [Theory]
    [InlineData("pl", "Narzędzia wspomagające pracę psychologa i terapeuty.", "Kolory osobowości", "Przejdź do ankiety")]
    [InlineData("en", "Tools that support the work of psychologists and therapists.", "Personality colors", "Go to questionnaire")]
    [InlineData("uk", "Інструменти на підтримку роботи психолога та терапевта.", "Кольори особистості", "Перейти до опитування")]
    public async Task HomeRendersLocalizedSurveyLink(string language, string lead, string surveyTitle, string linkText)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<HomePage>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Contains(lead, html);
            Assert.Contains(surveyTitle, html);
            Assert.Contains(linkText, html);
            Assert.Contains("href=\"survey\"", html);
            Assert.Matches("class=\"home-hero-image\" src=\"images/conversation-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Matches("class=\"home-card-image\" src=\"images/personality-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }
}
