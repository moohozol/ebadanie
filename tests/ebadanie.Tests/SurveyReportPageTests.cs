using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyReportPageTests
{
    private static MindColorsPageContentProvider ContentProvider => MindColorsTestContent.Provider;

    [Fact]
    public void SavedReportEntryIsAnonymousAndHasBothRoutes()
    {
        var type = typeof(SurveyReportOpen);
        Assert.True(Attribute.IsDefined(type, typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute)));
        var routes = type.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>()
            .Select(route => route.Template);
        Assert.Contains("/mindcolors/report/open", routes);
        Assert.Contains("/survey/report/open", routes);
    }

    [Theory]
    [InlineData("pl", "Twoje wyniki z kwestionariusza", "„Kolory umysłu”", "Twoje wyniki", "Poznaj swój wynik i spójrz na siebie oraz innych ludzi z różnych perspektyw.", "Poziom: Niski", "Poziom: Średni", "Poziom: Wysoki", "Interpretacja wyników", "Cechy, które postrzegasz u siebie jako dominujące")]
    [InlineData("en", "Your results from the questionnaire", "Mind Colors", "Your results", "Explore your results and look at yourself and others from different perspectives.", "Level: Low", "Level: Medium", "Level: High", "Interpreting your results", "Traits you see as dominant in yourself")]
    [InlineData("uk", "Ваші результати за опитувальником", "«Кольори розуму»", "Ваші результати", "Ознайомтеся зі своїм результатом і погляньте на себе та інших людей з різних перспектив.", "Рівень: Низький", "Рівень: Середній", "Рівень: Високий", "Інтерпретація результатів", "Риси, які ви вважаєте домінантними у себе")]
    public async Task CompletedReportRendersLocalizedHeroAndResults(string language, string title, string name, string resultsTitle, string lead, string low, string medium, string high, string interpretation, string dominantTraits)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var definition = await ContentProvider.LoadAsync(language);
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, definition);
            foreach (var row in definition.Definition.Rows)
            {
                flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Matches($"<h1[^>]*>{Regex.Escape(title)}\\s*<span class=\"survey-report-name\"[^>]*>{Regex.Escape(name)}</span></h1>",
                Regex.Replace(html, "<!--.*?-->", ""));
            Assert.Contains(resultsTitle, html);
            Assert.Contains(lead, html);
            Assert.Contains(definition.PageTexts["SurveyReportDownloadPdf"], html);
            Assert.Contains(definition.PageTexts["SurveyPercentageChart"], html);
            Assert.Contains(interpretation, html);
            Assert.Contains(dominantTraits, html);
            Assert.Contains("class=\"app-page survey-report-page\"", html);
            Assert.Contains("class=\"app-page-hero survey-report-header\"", html);
            Assert.Matches("class=\"survey-score-art survey-recommendation-mark color-red\" aria-hidden=\"true\"", html);
            Assert.Matches("class=\"survey-score-art survey-recommendation-mark color-blue\" aria-hidden=\"true\"", html);
            Assert.Matches("class=\"survey-report-image\" src=\"images/report-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Contains("class=\"survey-results\"", html);
            Assert.Contains("report-save-choice", html);
            Assert.Contains("class=\"survey-save-choice\"", html);
            Assert.Contains("rz-switch", html);
            Assert.Contains("for=\"report-save-choice-input\"", html);
            Assert.DoesNotContain("report-access-title", html);
            Assert.Contains("rz-chart", html);
            Assert.Contains("class=\"survey-chart-visual\" aria-hidden=\"true\"", html);
            Assert.Equal(4, html.Split("class=\"survey-score color-", StringSplitOptions.None).Length - 1);
            foreach (var color in new[] { "red", "blue", "yellow", "green" })
            {
                Assert.Matches($"class=\"survey-score color-{color}\"[^>]*>\\s*<img class=\"survey-score-illustration(?: survey-score-illustration-dominant)?\" src=\"images/survey-profile-{color}\\.png\" alt(?:=\"\")? aria-hidden=\"true\"[^>]*>\\s*<h3", html);
            }
            Assert.Equal(4, html.Split("class=\"survey-percentage-row color-", StringSplitOptions.None).Length - 1);
            Assert.Matches($"(?s)class=\"survey-score color-red\"(?:(?!</article>).)*?<strong[^>]*>{high}</strong>", html);
            Assert.Matches($"(?s)class=\"survey-score color-blue\"(?:(?!</article>).)*?<strong[^>]*>{high}</strong>", html);
            Assert.Matches($"(?s)class=\"survey-score color-yellow\"(?:(?!</article>).)*?<p[^>]*>\\s*{medium}\\s*</p>", html);
            Assert.Matches($"(?s)class=\"survey-score color-green\"(?:(?!</article>).)*?<p[^>]*>\\s*{low}\\s*</p>", html);
            var redTrait = definition.Definition.Rows[0].Traits.Single(trait => trait.Color == SurveyColor.Red);
            Assert.Contains(definition.TraitTexts[redTrait.Id], html);
            Assert.Contains(definition.RecommendationDescriptions["competing"]["4"], html);
            Assert.DoesNotContain(definition.RecommendationDescriptions["competing"]["3"], html);
            if (definition.ReportReflection is { } reflection)
            {
                Assert.Contains(reflection.Title, html);
                Assert.All(reflection.Paragraphs, paragraph => Assert.Contains(paragraph, html));
                Assert.Contains(reflection.ColorPromptsTitle, html);
                Assert.All(definition.ColorReflectionPrompts[SurveyColor.Red],
                    prompt => Assert.Contains(prompt, html));
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", SurveyColor.Red)]
    [InlineData("pl", SurveyColor.Blue)]
    [InlineData("pl", SurveyColor.Yellow)]
    [InlineData("pl", SurveyColor.Green)]
    [InlineData("en", SurveyColor.Red)]
    [InlineData("en", SurveyColor.Blue)]
    [InlineData("en", SurveyColor.Yellow)]
    [InlineData("en", SurveyColor.Green)]
    [InlineData("uk", SurveyColor.Red)]
    [InlineData("uk", SurveyColor.Blue)]
    [InlineData("uk", SurveyColor.Yellow)]
    [InlineData("uk", SurveyColor.Green)]
    public async Task ExampleReportIsMarkedAndDoesNotTouchTheCurrentSurvey(string language, SurveyColor featuredColor)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var content = await ContentProvider.LoadAsync(language);
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, content);
            var partialRow = content.Definition.Rows[0];
            var partialRanking = partialRow.Traits.Reverse().Select(trait => trait.Id).ToArray();
            flow.Session.SetRanking(partialRow.Id, partialRanking);

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SurveyReport.ExampleColor)] = featuredColor.ToString()
            });
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>(parameters)).ToHtmlString()));

            Assert.Contains(content.PageTexts["SurveyExampleReportNotice"], html);
            Assert.Contains(content.PageTexts["SurveyExampleReportHeroTitle"], html);
            Assert.Contains(content.PageTexts["SurveyExampleReportResultsTitle"], html);
            Assert.Contains(content.PageTexts["SurveyExampleReportRecommendationsTitle"], html);
            Assert.Contains("class=\"survey-results\"", html);
            Assert.Contains("class=\"survey-recommendations\"", html);
            Assert.DoesNotContain("report-save-choice", html);
            Assert.DoesNotContain(content.PageTexts["SurveyReportDownloadPdf"], html);
            Assert.DoesNotContain(content.PageTexts["SurveyRestart"], html);
            Assert.Null(flow.Result);
            Assert.Equal(partialRanking, flow.Session.GetAnswer(partialRow.Id).RankedTraitIds);
            Assert.False(flow.Session.GetAnswer(partialRow.Id).IsConfirmed);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(SurveyColor.Red, "#fc9e8b")]
    [InlineData(SurveyColor.Blue, "#92b2fb")]
    [InlineData(SurveyColor.Yellow, "#fdd37d")]
    [InlineData(SurveyColor.Green, "#8cc8b2")]
    public void ChartColorsMatchPdfBarColors(SurveyColor color, string expected)
    {
        var (red, green, blue) = SurveyColorPalette.GetBarColor(color);
        Assert.Equal(expected, SurveyColorPalette.GetBarColorHex(color));
        Assert.Equal(expected, $"#{red:x2}{green:x2}{blue:x2}");
    }

    [Theory]
    [InlineData("pl", "Skopiuj link do raportu")]
    [InlineData("en", "Copy link to the report")]
    [InlineData("uk", "Скопіювати посилання на звіт")]
    public async Task SavedReportOffersLocalizedPrivateLinkCopy(string language, string buttonText)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var content = await ContentProvider.LoadAsync(language);
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, content);
            foreach (var row in content.Definition.Rows)
            {
                flow.Session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }
            const string code = "abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG";
            flow.SetSavedReport(SurveyReportSnapshot.Create(flow), code);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["ReportStorage:PublicBaseUrl"] = "https://example.test/app/" })
                .Build();
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IConfiguration>(configuration)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString()));

            Assert.Contains(buttonText, html);
            Assert.Contains($"data-report-url=\"https://example.test/app/mindcolors/report#report={code}\"", html);
            Assert.Contains("onclick=\"mindColorsReport.copyLink(this)\"", html);
            Assert.Contains(content.PageTexts["SurveyReportCopySuccess"], html);
            Assert.Contains(content.PageTexts["SurveyReportCopyError"], html);
            Assert.Matches("id=\"report-copy-success\" role=\"status\" hidden", html);
            Assert.Matches("id=\"report-copy-error\" role=\"alert\" hidden", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task PercentageCardsAndAccessibleBarsRoundOnlyTheirDisplayedValues()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            var definition = await ContentProvider.LoadAsync("en");
            var flow = new SurveyFlowState();
            flow.StartOrResume("en", definition);
            for (var index = 0; index < definition.Definition.Rows.Count; index++)
            {
                var row = definition.Definition.Rows[index];
                var traitsByColor = row.Traits.ToDictionary(trait => trait.Color);
                var ranking = index == 0
                    ? new[] { SurveyColor.Blue, SurveyColor.Red, SurveyColor.Yellow, SurveyColor.Green }
                    : new[] { SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green };
                flow.Session.SetRanking(row.Id, ranking.Select(color => traitsByColor[color].Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString()));

            foreach (var (color, roundedPercentage) in new[]
            {
                (SurveyColor.Red, 98),
                (SurveyColor.Blue, 77),
                (SurveyColor.Yellow, 50),
                (SurveyColor.Green, 25)
            })
            {
                var score = flow.Result!.Scores.Single(item => item.Color == color);
                Assert.Equal(color is SurveyColor.Red or SurveyColor.Blue, score.Percentage != Math.Truncate(score.Percentage));
                var scoreCard = Regex.Match(
                    html,
                    $"(?s)<article class=\"survey-score color-{color.ToString().ToLowerInvariant()}\"[^>]*>.*?</article>").Value;
                Assert.NotEmpty(scoreCard);
                var strongValues = Regex.Matches(scoreCard, "<strong[^>]*>.*?</strong>")
                    .Select(match => match.Value)
                    .ToArray();
                Assert.Contains(strongValues, value => value.EndsWith($">{roundedPercentage}%</strong>", StringComparison.Ordinal));
                Assert.Matches("<p[^>]*>\\s*<strong[^>]*>\\d+%</strong>\\s*<span[^>]*>[^<]+</span>\\s*</p>", scoreCard);

                var percentage = score.Percentage.ToString(CultureInfo.InvariantCulture);
                var colorName = color.ToString().ToLowerInvariant();
                var chartRow = Regex.Match(
                    html,
                    $"(?s)<li class=\"survey-percentage-row color-{colorName}\"[^>]*>.*?</li>").Value;
                Assert.NotEmpty(chartRow);
                Assert.Contains($"aria-labelledby=\"survey-percentage-{colorName}-label\"", chartRow);
                Assert.Contains($"aria-valuenow=\"{percentage}\"", chartRow);
                Assert.Contains($"aria-valuetext=\"{roundedPercentage}%\"", chartRow);
                Assert.Contains($"style=\"width: {percentage}%\"", chartRow);
                Assert.Matches($"<span class=\"survey-percentage-value\"[^>]*aria-hidden=\"true\"[^>]*>{roundedPercentage}%</span>", chartRow);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", "Nie wszystkie zestawy są jeszcze potwierdzone", "Wróć do kwestionariusza i potwierdź kolejność w każdym zestawie. Gdy wszystkie będą potwierdzone, raport będzie gotowy tutaj.", "Wróć do kwestionariusza")]
    [InlineData("en", "Some trait sets still need your confirmation", "Return to the questionnaire and confirm the order in each set. Once all sets are confirmed, your report will be ready here.", "Return to questionnaire")]
    [InlineData("uk", "Ще не всі набори підтверджено", "Поверніться до опитувальника й підтвердьте порядок у кожному наборі. Коли підтвердите всі набори, звіт буде доступний тут.", "Повернутися до опитувальника")]
    public async Task IncompleteReportExplainsHowToContinueInEachLanguage(string language, string title, string message, string returnLabel)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var definition = await ContentProvider.LoadAsync(language);
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, definition);

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString()));

            Assert.Contains("class=\"survey-report-incomplete\"", html);
            Assert.Contains(title, html);
            Assert.Contains(message, html);
            Assert.Contains(returnLabel, html);
            Assert.Contains("rz-textbox", html);
            Assert.Contains("for=\"report-access-code\"", html);
            Assert.Contains("class=\"app-form-field report-code-field\"", html);
            Assert.Contains("src=\"images/report-hero.png\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", "Otwórz zapisany raport", "Kod dostępu lub link do raportu")]
    [InlineData("en", "Open a saved report", "Report access code or link")]
    [InlineData("uk", "Відкрити збережений звіт", "Код доступу або посилання на звіт")]
    public async Task SavedReportEntryUsesLocalizedRadzenInputAndIllustration(string language, string title, string label)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton(new SurveyFlowState())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReportOpen>()).ToHtmlString()));

            Assert.Contains(title, html);
            Assert.Contains(label, html);
            Assert.Contains("for=\"report-open-code\"", html);
            Assert.Contains("class=\"app-form-field report-code-field\"", html);
            Assert.Contains("id=\"report-open-code\"", html);
            Assert.Contains("rz-textbox", html);
            Assert.Contains("maxlength=\"2048\"", html);
            Assert.Contains("src=\"images/report-hero.png\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", "Cechy ocenione na 3 punkty:", "Cechy, które postrzegasz u siebie jako dominujące")]
    [InlineData("en", "Traits ranked 3 points:", "Traits you see as dominant in yourself")]
    [InlineData("uk", "Риси, оцінені на 3 бали:", "Риси, які ви вважаєте домінантними у себе")]
    public async Task FallbackTraitsUseTheWeightThreeHeading(string language, string fallback, string dominant)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var definition = await ContentProvider.LoadAsync(language);
            var flow = new SurveyFlowState();
            flow.StartOrResume(language, definition);
            for (var index = 0; index < definition.Definition.Rows.Count; index++)
            {
                var row = definition.Definition.Rows[index];
                var others = new[] { SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green };
                var colors = new[] { others[index % 3], SurveyColor.Red, others[(index + 1) % 3], others[(index + 2) % 3] };
                var traits = row.Traits.ToDictionary(trait => trait.Color);
                flow.Session.SetRanking(row.Id, colors.Select(color => traits[color].Id).ToArray());
                flow.Session.ConfirmRow(row.Id);
            }

            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString()));
            Assert.Contains(fallback, html);
            Assert.DoesNotContain(dominant, html);
            Assert.Contains("class=\"survey-score-art survey-recommendation-mark color-red\" aria-hidden=\"true\"", html);
            Assert.Contains("src=\"images/survey-profile-red.png\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(SurveyColor.Red, "red")]
    [InlineData(SurveyColor.Blue, "blue")]
    [InlineData(SurveyColor.Yellow, "yellow")]
    [InlineData(SurveyColor.Green, "green")]
    public async Task RecommendationBlockUsesItsColor(SurveyColor color, string cssColor)
    {
        var definition = await ContentProvider.LoadAsync("pl");
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", definition);
        foreach (var row in definition.Definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color == color ? 0 : 1).Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        await using var services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton(ContentProvider)
            .AddSingleton<SurveyReportPdfService>()
            .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
            .AddSingleton<Radzen.TooltipService>()
            .AddSingleton(flow)
            .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
            .AddSingleton<NavigationManager, TestNavigationManager>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString());

        Assert.Contains($"class=\"survey-recommendation color-{cssColor}\"", html);
        Assert.Contains($"class=\"survey-score-art survey-recommendation-mark color-{cssColor}\"", html);
        Assert.Matches($"(?s)class=\"survey-recommendation-traits\"[^>]*>\\s*<img class=\"survey-recommendation-illustration\" src=\"images/survey-profile-{cssColor}\\.png\" alt(?:=\"\")? aria-hidden=\"true\"[^>]*>\\s*<div[^>]*>\\s*<h4[^>]*>.*?</h4>\\s*<ul[^>]*>\\s*<li", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyAnUnambiguousLeaderHasAnEnlargedShape(bool tie)
    {
        var definition = await ContentProvider.LoadAsync("pl");
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", definition);
        for (var index = 0; index < definition.Definition.Rows.Count; index++)
        {
            var row = definition.Definition.Rows[index];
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
            .AddSingleton(ContentProvider)
            .AddSingleton<SurveyReportPdfService>()
            .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
            .AddSingleton<Radzen.TooltipService>()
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
            Assert.DoesNotContain("survey-score-illustration-dominant", html);
        }
        else
        {
            Assert.Equal(SurveyColor.Red, flow.Result!.DominantColor);
            Assert.Equal(1, html.Split("survey-score-illustration-dominant", StringSplitOptions.None).Length - 1);
            Assert.Matches("class=\"survey-score color-red\"[^>]*>\\s*<img class=\"survey-score-illustration survey-score-illustration-dominant\"", html);
        }
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/survey/report");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ebadanie";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
