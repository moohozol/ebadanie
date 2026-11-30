using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using MindColors.Components.Pages;
using MindColors.Features.Survey;
using Xunit;

namespace MindColors.Tests;

public sealed class SurveyReportPageTests
{
    [Theory]
    [InlineData("pl", "Raport z badania kwestionariuszem Kolory osobowości", "Poznaj swój wynik i spójrz na siebie oraz innych ludzi z różnych perspektyw.", "Poziom: Niski", "Poziom: Średni", "Poziom: Wysoki")]
    [InlineData("en", "Personality colors questionnaire report", "Explore your results and look at yourself and others from different perspectives.", "Level: Low", "Level: Medium", "Level: High")]
    [InlineData("uk", "Звіт за опитувальником Кольори особистості", "Ознайомтеся зі своїм результатом і погляньте на себе та інших людей з різних перспектив.", "Рівень: Низький", "Рівень: Середній", "Рівень: Високий")]
    public async Task CompletedReportRendersLocalizedHeroAndResults(string language, string title, string lead, string low, string medium, string high)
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
                flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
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
                Assert.Matches($"class=\"survey-score color-{color}\"[^>]*>\\s*<div class=\"survey-score-art(?: survey-score-art-dominant)?\" aria-hidden=\"true\"[^>]*></div>\\s*<h3", html);
            }
            Assert.Matches($"(?s)class=\"survey-score color-red\"(?:(?!</article>).)*?<strong[^>]*>{high}</strong>", html);
            Assert.Matches($"(?s)class=\"survey-score color-blue\"(?:(?!</article>).)*?<strong[^>]*>{high}</strong>", html);
            Assert.Matches($"(?s)class=\"survey-score color-yellow\"(?:(?!</article>).)*?<p[^>]*>\\s*{medium}\\s*</p>", html);
            Assert.Matches($"(?s)class=\"survey-score color-green\"(?:(?!</article>).)*?<p[^>]*>\\s*{low}\\s*</p>", html);
            var descriptions = SurveyRecommendations.LoadDescriptions(
                Path.Combine(AppContext.BaseDirectory, "Features", "Survey", "Data"), definition);
            Assert.Contains(definition.Rows[0].Traits.Single(trait => trait.Color == SurveyColor.Red).Text, html);
            Assert.Contains(descriptions["competing"]["4"], html);
            Assert.DoesNotContain(descriptions["competing"]["3"], html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyAnUnambiguousLeaderHasAnEnlargedShape(bool tie)
    {
        var definition = SurveyDataLoader.Load(Path.Combine(AppContext.BaseDirectory, "SurveyData", "survey.pl.json"));
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", definition);
        for (var index = 0; index < definition.Rows.Count; index++)
        {
            var row = definition.Rows[index];
            var colors = !tie ? [SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green]
                : index < 12
                    ? Enumerable.Range(0, 4).Select(offset => (SurveyColor)(((4 - index % 4) + offset) % 4)).ToArray()
                    : index == 12 ? [SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green]
                    : index == 13 ? [SurveyColor.Yellow, SurveyColor.Red, SurveyColor.Blue, SurveyColor.Green]
                    : new[] { SurveyColor.Blue, SurveyColor.Green, SurveyColor.Red, SurveyColor.Yellow };
            var traits = row.Traits.ToDictionary(trait => trait.Color);
            flow.Session.SetRanking(row.Id, colors.Select(color => traits[color].Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        await using var services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton(flow)
            .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
            .AddSingleton<NavigationManager, TestNavigationManager>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString());

        if (tie)
        {
            Assert.Null(flow.Result!.DominantColor);
            Assert.DoesNotContain("survey-score-art-dominant", html);
        }
        else
        {
            Assert.Equal(SurveyColor.Red, flow.Result!.DominantColor);
            Assert.Equal(1, html.Split("survey-score-art-dominant", StringSplitOptions.None).Length - 1);
            Assert.Matches("class=\"survey-score color-red\"[^>]*>\\s*<div class=\"survey-score-art survey-score-art-dominant\"", html);
        }
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/survey/report");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "MindColors";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
