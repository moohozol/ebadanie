using System.Collections;
using System.Globalization;
using System.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;
using HomePage = Ebadanie.Components.Pages.Index;
using LicensePage = Ebadanie.Components.Pages.License;

namespace Ebadanie.Tests;

public sealed class HomePageTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task HomeRendersPublicHeroAndAllFeatureCards(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<HomePage>()).ToHtmlString());

            Assert.Contains("class=\"app-page home-page\"", html);
            Assert.Contains("class=\"app-page-hero home-hero\"", html);
            Assert.Equal(2, html.Split("class=\"home-hero-lead\"").Length - 1);
            Assert.Contains("href=\"advent-calendar\"", html);
            Assert.Contains("href=\"mindcolors\"", html);
            Assert.Contains("href=\"eval360\"", html);
            Assert.Contains("class=\"app-link-button home-card-link\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task LicensePageRendersPubliclyWithMitReference()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton<IJSRuntime, NoopJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LicensePage>()).ToHtmlString());

        Assert.Contains("class=\"app-page license-page\"", html);
        Assert.Contains("class=\"app-page-hero license-hero\"", html);
        Assert.Contains("https://opensource.org/license/mit", html);
    }

    [Fact]
    public void HomeAndLicenseRoutesArePublic()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(HomePage), typeof(AllowAnonymousAttribute)));
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(LicensePage), typeof(AllowAnonymousAttribute)));
    }

    [Fact]
    public async Task PolishMindColorsResourcesUseQuestionnaireTerminology()
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var polish = resources.GetResourceSet(CultureInfo.GetCultureInfo("pl"), true, false);
        Assert.NotNull(polish);
        foreach (DictionaryEntry entry in polish)
        {
            if (entry.Key is string key && !key.StartsWith("Eval360", StringComparison.Ordinal) && entry.Value is string text)
            {
                Assert.DoesNotContain("ankiet", text, StringComparison.OrdinalIgnoreCase);
            }
        }

        var mindColors = await MindColorsTestContent.Provider.LoadAsync("pl");
        Assert.Equal("Wróć do kwestionariusza", mindColors.PageTexts["SurveyReturnToSurvey"]);
    }

    private sealed class NoopJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }
}
