using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MindColors.Components.Pages;
using MindColors.Features.Survey;
using Xunit;

namespace MindColors.Tests;

public sealed class SurveyReportPageTests
{
    [Theory]
    [InlineData("pl", "Raport z badania kwestionariuszem Kolory osobowości", "Poznaj swój wynik i spójrz na siebie oraz innych ludzi z różnych perspektyw.")]
    [InlineData("en", "Personality colors questionnaire report", "Explore your results and look at yourself and others from different perspectives.")]
    [InlineData("uk", "Звіт за опитувальником Кольори особистості", "Ознайомтеся зі своїм результатом і погляньте на себе та інших людей з різних перспектив.")]
    public async Task CompletedReportRendersLocalizedHeroAndResults(string language, string title, string lead)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var definition = SurveyDataLoader.Load(Path.Combine(AppContext.BaseDirectory, "SurveyData", $"survey.{language}.json"));
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, definition);
            foreach (var row in definition.Rows)
            {
                flow.Session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(flow)
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Contains(title, html);
            Assert.Contains(lead, html);
            Assert.Matches("class=\"survey-report-image\" src=\"images/report-hero.svg\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Contains("class=\"survey-results\"", html);
            Assert.Equal(4, html.Split("class=\"survey-score color-", StringSplitOptions.None).Length - 1);
            foreach (var color in new[] { "red", "blue", "yellow", "green" })
            {
                Assert.Matches($"class=\"survey-score color-{color}\"[^>]*>\\s*<div class=\"survey-score-art\" aria-hidden=\"true\"[^>]*></div>\\s*<h3", html);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/survey/report");
    }
}
