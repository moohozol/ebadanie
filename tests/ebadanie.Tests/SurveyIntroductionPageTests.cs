using System.Globalization;
using System.Net;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyIntroductionPageTests
{
    private static MindColorsPageContentProvider ContentProvider => MindColorsTestContent.Provider;

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task IntroductionRendersAllLocalizedPortraitsAndQuestionnaireLink(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.CurrentUICulture = culture;
            var definition = await ContentProvider.LoadAsync(language);
            await using var services = CreateServices();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));

            Assert.Contains(definition.PageTexts["ColorIntroductionLead"], html);
            Assert.Contains("class=\"app-page color-introduction\"", html);
            Assert.Contains("class=\"app-page-hero color-introduction-hero\"", html);
            Assert.Matches("class=\"color-introduction-hero-image\" src=\"images/introduction-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Contains("href=\"mindcolors\"", html);
            Assert.Contains("class=\"app-link-button color-introduction-link\"", html);
            foreach (var color in Enum.GetValues<SurveyColor>())
            {
                var name = color.ToString().ToLowerInvariant();
                Assert.Contains(definition.ColorNames[color], html);
                Assert.Contains(definition.ColorIntroductionStories[color], html);
                Assert.Contains($"id=\"portrait-{name}\"", html);
                Assert.Contains($"src=\"images/survey-profile-{name}.png\"", html);
            }
            Assert.NotNull(definition.BookReference);
            Assert.Contains(definition.BookReference.Title, html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task PolishPortraitsHaveTheRequestedLengthAndIntroduction()
    {
        var definition = await ContentProvider.LoadAsync("pl");
        Assert.StartsWith("Wyobraź sobie człowieka, który mówi o tym, jak myśli i działa…",
            definition.PageTexts["ColorIntroductionLead"]);
        foreach (var color in Enum.GetValues<SurveyColor>())
        {
            var story = definition.ColorIntroductionStories[color];
            Assert.NotNull(story);
            Assert.InRange(story.Length, 500, 1000);
        }
    }

    [Fact]
    public void IntroductionRouteIsPublic()
    {
        var type = typeof(SurveyIntroduction);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/survey/introduction");
        Assert.NotNull(type.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData("pl", "Wprowadzenie")]
    [InlineData("en", "Introduction")]
    [InlineData("uk", "Вступ")]
    public void IntroductionMenuLabelIsLocalized(string language, string label)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(label, resources.GetString("SidebarColorDescription", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona:", "Erikson, T. (2024).", "Otoczeni przez idiotów", " (M. Maruszkin, Trans.). Wielka Litera.", "4LWa0AEACAAJ")]
    [InlineData("pl-PL", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona:", "Erikson, T. (2024).", "Otoczeni przez idiotów", " (M. Maruszkin, Trans.). Wielka Litera.", "4LWa0AEACAAJ")]
    [InlineData("en", "This tool was inspired by Thomas Erikson's book:", "Erikson, T. (2019).", "Surrounded by idiots: The four types of human behaviour (or, how to understand those who cannot be understood)", ". Vermilion.", "qs__uwEACAAJ")]
    [InlineData("en-GB", "This tool was inspired by Thomas Erikson's book:", "Erikson, T. (2019).", "Surrounded by idiots: The four types of human behaviour (or, how to understand those who cannot be understood)", ". Vermilion.", "qs__uwEACAAJ")]
    [InlineData("uk", "Натхненням для створення інструмента стала книга Томаса Еріксона:", "Еріксон, Т. (2020).", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", ". Glagoslav Publications.", "JwDfDwAAQBAJ")]
    [InlineData("uk-UA", "Натхненням для створення інструмента стала книга Томаса Еріксона:", "Еріксон, Т. (2020).", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", ". Glagoslav Publications.", "JwDfDwAAQBAJ")]
    public async Task IntroductionEndsWithLocalizedBookReference(string language, string attribution, string authorYear, string title, string publication, string editionId)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = CreateServices();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));
            var reference = (await ContentProvider.LoadAsync(language)).BookReference!;

            var url = $"https://books.google.com/books?id={editionId}";
            var href = $"href=\"{url}\"";
            Assert.Equal(attribution, reference.Inspiration);
            Assert.Equal(authorYear, reference.AuthorYear);
            Assert.Equal(title, reference.Title);
            Assert.Equal(publication, reference.Publication);
            Assert.Equal(url, reference.Url);
            Assert.Contains(attribution, html);
            Assert.Matches($@"{Regex.Escape(authorYear)} <cite\b[^>]*>{Regex.Escape(title)}</cite>{Regex.Escape(publication)}</p>\s*<a class=""app-link-button color-introduction-book-link"" {Regex.Escape(href)}[^>]*>{Regex.Escape(url)}</a>", html);
            Assert.True(html.IndexOf("href=\"mindcolors\"", StringComparison.Ordinal) < html.IndexOf(href, StringComparison.Ordinal));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", "Poznaj opisy kolorów")]
    [InlineData("en", "Explore the color descriptions")]
    [InlineData("uk", "Ознайомитися з описами кольорів")]
    public async Task SurveyHeroLinksToLocalizedIntroduction(string language, string linkText)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddOptions()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyFlowState>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<Survey>()).ToHtmlString()));

            Assert.Contains("class=\"app-page survey-page\"", html);
            Assert.Contains("class=\"app-page-hero survey-hero\"", html);
            Assert.Contains("class=\"app-link-button survey-introduction-link\" href=\"mindcolors/introduction\"", html);
            Assert.Contains(linkText, html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task DevelopmentShortcutVisibilityFollowsHostEnvironment(string environmentName, bool isVisible)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddOptions()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment(environmentName))
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyFlowState>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<Survey>()).ToHtmlString());

            Assert.Equal(isVisible, html.Contains("class=\"survey-dev-button\"", StringComparison.Ordinal));
            Assert.Equal(isVisible, html.Contains("Generate random data", StringComparison.Ordinal));
            if (isVisible)
            {
                Assert.Equal(2, html.Split("class=\"survey-dev-button\"", StringSplitOptions.None).Length - 1);
            }
        }

        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging()
        .AddLocalization()
        .AddOptions()
        .AddSingleton(ContentProvider)
        .BuildServiceProvider();

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/survey");
    }

    private sealed class TestJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new InvalidOperationException("JavaScript is not available during static rendering.");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            throw new InvalidOperationException("JavaScript is not available during static rendering.");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public TestEnvironment(string environmentName = "Development") => EnvironmentName = environmentName;

        public string ApplicationName { get; set; } = "ebadanie";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; }
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
