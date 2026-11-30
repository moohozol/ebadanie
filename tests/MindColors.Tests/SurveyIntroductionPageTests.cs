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
using MindColors.Components.Pages;
using MindColors.Features.Survey;
using Xunit;

namespace MindColors.Tests;

public sealed class SurveyIntroductionPageTests
{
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
            var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));

            Assert.Contains(resources.GetString("ColorIntroductionLead", culture)!, html);
            Assert.Contains("href=\"survey\"", html);
            foreach (var color in Enum.GetValues<SurveyColor>())
            {
                var name = color.ToString().ToLowerInvariant();
                var story = resources.GetString($"ColorIntroduction{color}Story", culture);
                Assert.False(string.IsNullOrWhiteSpace(story));
                Assert.Contains(story, html);
                Assert.Contains($"id=\"portrait-{name}\"", html);
                Assert.Contains($"src=\"images/survey-profile-{name}.svg\"", html);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void PolishPortraitsHaveTheRequestedLengthAndIntroduction()
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo("pl");
        Assert.StartsWith("Wyobraź sobie człowieka, który mówi o tym, jak myśli i działa…",
            resources.GetString("ColorIntroductionLead", culture));
        foreach (var color in Enum.GetValues<SurveyColor>())
        {
            var story = resources.GetString($"ColorIntroduction{color}Story", culture);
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
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(label, resources.GetString("SidebarColorDescription", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona", "Otoczeni przez idiotów", "4LWa0AEACAAJ")]
    [InlineData("pl-PL", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona", "Otoczeni przez idiotów", "4LWa0AEACAAJ")]
    [InlineData("en", "This tool was inspired by Thomas Erikson's book", "Surrounded by Idiots", "qs__uwEACAAJ")]
    [InlineData("en-GB", "This tool was inspired by Thomas Erikson's book", "Surrounded by Idiots", "qs__uwEACAAJ")]
    [InlineData("uk", "Натхненням для створення інструмента стала книга Томаса Еріксона", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", "JwDfDwAAQBAJ")]
    [InlineData("uk-UA", "Натхненням для створення інструмента стала книга Томаса Еріксона", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", "JwDfDwAAQBAJ")]
    public async Task IntroductionEndsWithLocalizedBookReference(string language, string attribution, string title, string editionId)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));

            var href = $"href=\"https://books.google.com/books?id={editionId}\"";
            Assert.Contains(attribution, html);
            Assert.Matches($@"<cite\b[^>]*><a {Regex.Escape(href)}[^>]*>{Regex.Escape(title)}</a></cite>", html);
            Assert.True(html.IndexOf("href=\"survey\"", StringComparison.Ordinal) < html.IndexOf(href, StringComparison.Ordinal));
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
                .AddSingleton<SurveyDefinitionProvider>()
                .AddSingleton<SurveyFlowState>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<Survey>()).ToHtmlString()));

            Assert.Contains("class=\"survey-introduction-link\" href=\"survey/introduction\"", html);
            Assert.Contains(linkText, html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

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
        public string ApplicationName { get; set; } = "MindColors";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
