using System.Globalization;
using System.Net;
using System.Resources;
using System.Text.RegularExpressions;
using Ebadanie.Features.AdventCalendar;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Radzen;
using Xunit;

namespace Ebadanie.Tests;

public sealed class AdventCalendarTests
{
    [Theory]
    [InlineData("2026-11-30T22:59:00+00:00", 0)]
    [InlineData("2026-11-30T23:00:00+00:00", 1)]
    [InlineData("2026-12-03T22:59:00+00:00", 3)]
    [InlineData("2026-12-23T22:59:00+00:00", 23)]
    [InlineData("2026-12-24T22:59:00+00:00", 24)]
    [InlineData("2026-12-25T00:00:00+00:00", 24)]
    public void UnlocksDaysByWarsawCalendarDate(string instant, int expectedDayCount)
    {
        Assert.Equal(expectedDayCount,
            AdventCalendarSchedule.GetUnlockedDayCount(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void CalculatesNextRefreshAtWarsawMidnight()
    {
        var oneSecondBeforeMidnight = DateTimeOffset.Parse("2026-12-03T22:59:59+00:00", CultureInfo.InvariantCulture);

        Assert.Equal(TimeSpan.FromSeconds(1),
            AdventCalendarSchedule.UntilNextLocalMidnight(oneSecondBeforeMidnight));
    }

    [Theory]
    [InlineData("pl", "Kalendarz adwentowy 2026", "Czerwona · działanie")]
    [InlineData("en", "Advent Calendar 2026", "Red · action")]
    [InlineData("uk", "Адвент-календар 2026", "Червона · дія")]
    public async Task RendersOnlyUnlockedMessagesAndAllDays(string language, string expectedTitle, string expectedPerspective)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddRadzenComponents()
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .AddSingleton<TimeProvider>(new FixedTimeProvider(
                    DateTimeOffset.Parse("2026-12-03T22:59:00+00:00", CultureInfo.InvariantCulture)))
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<AdventCalendar>()).ToHtmlString()));

            Assert.Contains(expectedTitle, html);
            Assert.Contains(expectedPerspective, html);
            Assert.Contains("advent-day advent-day-open", html);
            Assert.Contains("advent-day advent-day-locked", html);
            Assert.Equal(24, Regex.Matches(html, "class=\"advent-day ").Count);
            Assert.Equal(3, Regex.Matches(html, "class=\"advent-day-card advent-day-trigger\"").Count);
            Assert.Equal(3, Regex.Matches(html, "aria-haspopup=\"dialog\"").Count);
            Assert.DoesNotContain("advent-survey-link", html);
            var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
            Assert.DoesNotContain(resources.GetString("AdventTemporaryNote", culture)!, html);
            var timezoneIndex = html.IndexOf("class=\"advent-timezone\"", StringComparison.Ordinal);
            var linkIndex = html.IndexOf("class=\"app-link-button advent-colors-link\"", StringComparison.Ordinal);

            Assert.Contains(resources.GetString("AdventColorsQuestionnaireLink", culture)!, html);
            Assert.Contains("href=\"/mindcolors\"", html);
            Assert.True(timezoneIndex >= 0 && linkIndex > timezoneIndex);
            Assert.Contains(resources.GetString("AdventMessage03", culture)!, html);
            Assert.DoesNotContain(resources.GetString("AdventMessage04", culture)!, html);
            Assert.Contains("Europe/Warsaw", html);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public async Task RendersCompleteAccessibleDayDialogWithoutCookiesOrQuestionnaireLinks()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo("pl");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddRadzenComponents()
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(AdventCalendarDayDialog.DayNumber)] = 3,
                [nameof(AdventCalendarDayDialog.Date)] = new DateOnly(2026, 12, 3),
                [nameof(AdventCalendarDayDialog.Perspective)] = "Yellow"
            });

            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<AdventCalendarDayDialog>(parameters)).ToHtmlString()));

            Assert.Contains("Kartka 03", html);
            Assert.Contains("3 grudnia", html);
            Assert.Contains("Żółta · możliwości", html);
            Assert.Contains(new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly)
                .GetString("AdventMessage03", culture)!, html);
            Assert.Contains("images/advent-tree.png", html);
            Assert.Contains("type=\"button\"", html);
            Assert.Contains("Zamknij", html);
            Assert.DoesNotContain("href=", html);
            Assert.DoesNotContain("cookie", html, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void ConfiguresCalendarDialogForKeyboardAndFocusAccessibility()
    {
        var root = FindRepositoryRoot();
        var calendar = File.ReadAllText(Path.Combine(root, "Features", "AdventCalendar", "AdventCalendar.razor"));
        var dialog = File.ReadAllText(Path.Combine(root, "Features", "AdventCalendar", "AdventCalendarDayDialog.razor"));

        Assert.Contains("aria-haspopup=\"dialog\"", calendar);
        Assert.Contains("CloseDialogOnEsc = true", calendar);
        Assert.Contains("AutoFocusFirstElement = true", calendar);
        Assert.Contains("CloseAriaLabel = L[\"AdventCardClose\"]", calendar);
        Assert.Contains("DialogService.Close()", dialog);
        Assert.Contains("type=\"button\"", dialog);
        Assert.DoesNotContain("href=", dialog);
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void ProvidesAllTwentyFourMessagesInEveryLanguage(string language)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo(language);

        for (var day = 1; day <= AdventCalendarSchedule.DayCount; day++)
        {
            Assert.False(string.IsNullOrWhiteSpace(resources.GetString($"AdventMessage{day:00}", culture)));
        }
    }

    [Theory]
    [InlineData("pl", "Otwórz kartkę: dzień {0}, {1}", "Kartka z kalendarza — {0}", "Kartka {0}", "Zamknij")]
    [InlineData("en", "Open calendar card: day {0}, {1}", "Advent calendar card — {0}", "Card {0}", "Close")]
    [InlineData("uk", "Відкрити картку: день {0}, {1}", "Картка адвент-календаря — {0}", "Картка {0}", "Закрити")]
    public void ProvidesCalendarDialogTextInEverySupportedLanguage(
        string language,
        string expectedOpenLabel,
        string expectedTitle,
        string expectedCardNumber,
        string expectedClose)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo(language);

        Assert.Equal(expectedOpenLabel, resources.GetString("AdventCardOpenLabel", culture));
        Assert.Equal(expectedTitle, resources.GetString("AdventCardDialogTitle", culture));
        Assert.Equal(expectedCardNumber, resources.GetString("AdventCardNumber", culture));
        Assert.Equal(expectedClose, resources.GetString("AdventCardClose", culture));
    }

    [Fact]
    public void EveryPolishMessageNamesItsMatchingPerspectiveColor()
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo("pl");
        var colorRoots = new[] { "czerwon", "niebies", "żółt", "zielon" };

        for (var day = 1; day <= AdventCalendarSchedule.DayCount; day++)
        {
            var message = resources.GetString($"AdventMessage{day:00}", culture)!;
            var expectedColorRoot = colorRoots[(day - 1) % colorRoots.Length];

            Assert.Contains(expectedColorRoot, message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void GreenCalendarMessagesUseRequestedWordingAndLocalizedTranslations()
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);

        Assert.Equal(
            "Zielona chwila bliskości: zapytajmy, czy ktoś woli pogawędkę, przytulasa, pomoc czy spokojne towarzystwo.",
            resources.GetString("AdventMessage08", CultureInfo.GetCultureInfo("pl")));
        Assert.Contains("a hug", resources.GetString("AdventMessage08", CultureInfo.GetCultureInfo("en")));
        Assert.Contains("обійми", resources.GetString("AdventMessage08", CultureInfo.GetCultureInfo("uk")));

        Assert.Equal(
            "Zielony gest troski: zamiast zgadywać, zapytajmy „czego byś potrzebował?” — bez presji.",
            resources.GetString("AdventMessage20", CultureInfo.GetCultureInfo("pl")));
        Assert.Contains("What would you need?", resources.GetString("AdventMessage20", CultureInfo.GetCultureInfo("en")));
        Assert.Contains("Що тобі було б потрібно?", resources.GetString("AdventMessage20", CultureInfo.GetCultureInfo("uk")));

        Assert.Equal(
            "Zielone życzenie: niech przy stole będzie miejsce na różne perspektywy, śmiech i dokładkę albo... może nikt nie przyjdzie? Schowam się pod koc i będę patrzeć na migoczące światełka. Spokojnych Świąt",
            resources.GetString("AdventMessage24", CultureInfo.GetCultureInfo("pl")));
        Assert.Contains("I’ll hide under a blanket", resources.GetString("AdventMessage24", CultureInfo.GetCultureInfo("en")));
        Assert.Contains("Сховаюся під ковдрою", resources.GetString("AdventMessage24", CultureInfo.GetCultureInfo("uk")));
    }

    [Fact]
    public void CalendarRouteIsPublic()
    {
        var type = typeof(AdventCalendar);

        Assert.Contains(type.GetCustomAttributes(typeof(RouteAttribute), false)
            .Cast<RouteAttribute>(), route => route.Template == "/advent-calendar");
        Assert.NotNull(type.GetCustomAttributes(typeof(AllowAnonymousAttribute), false).SingleOrDefault());
    }

    [Fact]
    public void CalendarUsesTheSharedApplicationLayout()
    {
        var layout = typeof(AdventCalendar).GetCustomAttributes(typeof(LayoutAttribute), false)
            .Cast<LayoutAttribute>()
            .SingleOrDefault();

        Assert.NotNull(layout);
        Assert.Equal(typeof(Ebadanie.Components.Layout.MainLayout), layout.LayoutType);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "wwwroot", "css", "site.css")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() =>
            Initialize("https://localhost/", "https://localhost/");
    }

    private sealed class TestJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier,
            CancellationToken cancellationToken,
            object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);
    }
}
