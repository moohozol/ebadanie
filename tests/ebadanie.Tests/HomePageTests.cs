using System.Collections;
using System.Globalization;
using System.Net;
using System.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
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
    [InlineData("pl", "To ćwiczenia refleksyjne, a nie narzędzia o potwierdzonej jakości psychometrycznej.", "Każdy z nas postrzega rzeczywistość ze swojej perspektywy. Rozgość się, poznaj nasze narzędzia i odkryj, jak różne spojrzenia mogą pomóc lepiej rozumieć siebie i innych oraz prowadzić wartościowe rozmowy.", "Kolory umysłu", "Przejdź do kwestionariusza", "Odkryj, które cechy są Ci bliskie, i wykorzystaj te spostrzeżenia, by z większą uważnością porozumiewać się z innymi.")]
    [InlineData("en", "These are reflective exercises, not psychometrically validated assessments.", "Each of us sees reality from our own perspective. Take a moment to explore our tools and discover how different viewpoints can help you better understand yourself and others—and have more meaningful conversations.", "Colors of the Mind", "Go to the questionnaire", "Discover which traits resonate with you, then put those insights to use in more thoughtful conversations with others.")]
    [InlineData("uk", "Це вправи для роздумів, а не методики з підтвердженою психометричною якістю.", "Кожен із нас сприймає дійсність по-своєму. Залишайтеся з нами, знайомтеся з нашими інструментами й відкрийте, як різні перспективи допомагають краще розуміти себе та інших і вести змістовні розмови.", "Кольори розуму", "Перейти до опитувальника", "Дізнайтеся, які риси вам близькі, і використовуйте ці спостереження, щоб уважніше спілкуватися з іншими.")]
    public async Task HomeRendersLocalizedSurveyLink(string language, string lead, string story, string surveyTitle, string linkText, string description)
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
            Assert.Contains(story, html);
            Assert.Contains(surveyTitle, html);
            Assert.Contains(linkText, html);
            Assert.Contains(description, html);
            Assert.Contains("class=\"app-page home-page\"", html);
            Assert.Contains("class=\"app-page-hero home-hero\"", html);
            Assert.Equal(2, html.Split("class=\"home-hero-lead\"").Length - 1);
            Assert.Contains("href=\"mindcolors\"", html);
            Assert.Contains("class=\"app-link-button home-card-link\"", html);
            Assert.Matches("class=\"home-hero-image\" src=\"images/conversation-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Matches("class=\"home-card-image\" src=\"images/personality-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task PolishUserFacingResourcesUseQuestionnaireTerminology()
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var polish = resources.GetResourceSet(CultureInfo.GetCultureInfo("pl"), true, false);
        Assert.NotNull(polish);
        foreach (DictionaryEntry entry in polish)
        {
            if (entry.Value is string text)
            {
                Assert.DoesNotContain("ankiet", text, StringComparison.OrdinalIgnoreCase);
            }
        }
        var mindColors = await MindColorsTestContent.Provider.LoadAsync("pl");
        Assert.Equal("Wróć do kwestionariusza", mindColors.PageTexts["SurveyReturnToSurvey"]);
    }

    [Theory]
    [InlineData("pl", "Poznaj siebie. Rozwijaj relacje.")]
    [InlineData("en", "Know yourself. Build stronger relationships.")]
    [InlineData("uk", "Пізнавай себе. Розвивай стосунки.")]
    public void SidebarDescriptionIsLocalized(string language, string expected)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("SidebarDescription", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Realizacja techniczna projektu oraz informacje powstały dzięki użyciu AI.")]
    [InlineData("en", "The technical implementation of this project and its information were created with the help of AI.")]
    [InlineData("uk", "Технічну реалізацію цього проєкту та інформаційні матеріали створено за допомогою ШІ.")]
    public void SidebarAiAttributionIsLocalized(string language, string expected)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("SidebarAiAttribution", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Treści objęte MIT są bezpłatne do użytku prywatnego i komercyjnego; przy rozpowszechnianiu zachowaj informację licencyjną.")]
    [InlineData("en", "MIT-licensed content is free for private and commercial use; retain the license notice when redistributing it.")]
    [InlineData("uk", "Вміст за ліцензією MIT можна безкоштовно використовувати для особистих і комерційних цілей; під час поширення зберігайте повідомлення про ліцензію.")]
    public void SidebarMitNoticeIsLocalized(string language, string expected)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("SidebarMitNotice", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Robimy to dla ludzi.", "Na co pozwala licencja MIT?", "Pełny tekst licencji MIT", "Kod aplikacji nie jest objęty tą licencją")]
    [InlineData("en", "We built this site for people.", "What the MIT License allows", "Full text of the MIT License", "The license does not cover the application code")]
    [InlineData("uk", "Ми створюємо цей сайт для людей.", "Що дозволяє ліцензія MIT", "Повний текст ліцензії MIT", "Ліцензія не поширюється на код застосунку")]
    public async Task LicensePageRendersLocalizedContentScopeAndTerms(string language, string intro, string permissionsTitle, string officialLink, string codeExclusion)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton<IJSRuntime, NoopJsRuntime>()
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<LicensePage>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Contains(intro, html);
            Assert.Contains(permissionsTitle, html);
            Assert.Contains(officialLink, html);
            Assert.Contains(codeExclusion, html);
            Assert.Contains("class=\"app-page-hero license-hero\"", html);
            Assert.Matches("class=\"license-hero-image\" src=\"images/license-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Contains("class=\"app-link-button license-reference-button\"", html);
            Assert.Equal(3, html.Split("class=\"license-section-icon\"").Length - 1);
            Assert.Contains("class=\"license-conditions-icon\"", html);
            Assert.DoesNotContain("info_outline", html);
            Assert.Contains("aria-hidden=\"true\"", html);
            Assert.Contains("https://opensource.org/license/mit", html);

            var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
            foreach (var key in new[]
            {
                "LicensePermissionUse",
                "LicensePermissionModify",
                "LicensePermissionDistribute",
                "LicensePermissionCommercial",
                "LicenseConditionsTitle",
                "LicenseNotice",
                "LicenseWarranty",
                "LicenseScope"
            })
            {
                var translated = resources.GetString(key, CultureInfo.GetCultureInfo(language));
                Assert.False(string.IsNullOrWhiteSpace(translated), $"Missing translation for {key} ({language}).");
                Assert.Contains(translated!, html);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void LicensePageIsPublicAndHasItsOwnRoute()
    {
        Assert.Contains(typeof(LicensePage).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>(),
            route => route.Template == "/license");
        Assert.NotEmpty(typeof(LicensePage).GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
    }

    private sealed class NoopJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);
    }
}
