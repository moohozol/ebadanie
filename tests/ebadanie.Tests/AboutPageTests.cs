using System.Globalization;
using System.Net;
using System.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using AboutPage = MindColors.Components.Pages.About;

namespace MindColors.Tests;

public sealed class AboutPageTests
{
    [Theory]
    [InlineData("pl", "Poznajmy się — po prostu, po ludzku", "Ten serwis wyrósł z lat szkoleń", "Psychologia, która służy relacjom", "Ludzie stojący za tym projektem", "Bez nas nie byłoby tego projektu", "Poznaj Kolory umysłu")]
    [InlineData("en", "Let's get to know one another — simply, human to human", "This site grew out of years of training", "Psychology that supports relationships", "The people behind this project", "This project wouldn't be the same without them", "Explore Colors of the Mind")]
    [InlineData("uk", "Познайоммося — просто, по-людськи", "Цей сайт виріс із багатьох років навчання", "Психологія, що допомагає будувати стосунки", "Люди, які стоять за цим проєктом", "Без них цього проєкту не було б", "Дізнатися про Кольори розуму")]
    public async Task AboutPageRendersLocalizedStoryTeamAndCallToAction(
        string language,
        string title,
        string lead,
        string approachTitle,
        string teamTitle,
        string petsTitle,
        string callToAction)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<AboutPage>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Contains(title, html);
            Assert.Contains(lead, html);
            Assert.Contains(approachTitle, html);
            Assert.Contains(teamTitle, html);
            Assert.Contains(petsTitle, html);
            Assert.Contains(callToAction, html);
            Assert.Contains("class=\"app-page about-page\"", html);
            Assert.Contains("class=\"app-page-hero about-hero\"", html);
            Assert.Matches("class=\"about-hero-image\" src=\"images/about-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Equal(4, html.Split("class=\"about-person-card").Length - 1);
            Assert.Equal(4, html.Split("class=\"about-person-icon-svg\"").Length - 1);
            Assert.Contains("class=\"app-link-button about-action-button\"", html);
            Assert.Contains("href=\"mindcolors/introduction\"", html);
            Assert.Matches("class=\"about-pets-image\" src=\"images/about-pets.png\" alt=\"[^\"]+\" loading=\"lazy\"", html);
            var teamEnd = html.IndexOf("</section>", html.IndexOf("class=\"about-team\"", StringComparison.Ordinal), StringComparison.Ordinal);
            var petsStart = html.IndexOf("class=\"about-pets", StringComparison.Ordinal);
            var purposeStart = html.IndexOf("class=\"about-purpose", StringComparison.Ordinal);
            Assert.True(teamEnd >= 0 && petsStart > teamEnd && purposeStart > petsStart);

            var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
            foreach (var key in new[]
            {
                "AboutApproachTitle",
                "AboutApproach",
                "AboutTeamTitle",
                "AboutTeamIntro",
                "AboutKrzysztofName",
                "AboutKrzysztofRole",
                "AboutKrzysztofDescription",
                "AboutDorotaName",
                "AboutDorotaRole",
                "AboutDorotaDescription",
                "AboutJakubName",
                "AboutJakubRole",
                "AboutJakubDescription",
                "AboutJoannaName",
                "AboutJoannaRole",
                "AboutJoannaDescription",
                "AboutPurposeTitle",
                "AboutPurpose",
                "AboutPetsTitle",
                "AboutPetsDescription",
                "AboutPetsNames",
                "AboutPetsImageAlt"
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

    [Theory]
    [InlineData("pl", "Wkrótce psycholog.")]
    [InlineData("en", "Soon to be a psychologist.")]
    [InlineData("uk", "Невдовзі стане психологом.")]
    public void JakubAndJoannaDescriptionsIncludeLocalizedSecondSentence(string language, string expectedSentence)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        foreach (var key in new[] { "AboutJakubDescription", "AboutJoannaDescription" })
        {
            var description = resources.GetString(key, CultureInfo.GetCultureInfo(language));
            Assert.False(string.IsNullOrWhiteSpace(description), $"Missing translation for {key} ({language}).");

            var sentences = description!.Split(". ", StringSplitOptions.None);
            Assert.True(sentences.Length >= 3, $"Expected at least three sentences for {key} ({language}).");
            Assert.Equal(expectedSentence, sentences[1] + ".");
        }
    }

    [Theory]
    [InlineData("pl", "Poznajmy się")]
    [InlineData("en", "Meet the team")]
    [InlineData("uk", "Познайоммося")]
    public void AboutMenuLabelIsLocalized(string language, string expected)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("SidebarAbout", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Właścicielka firmy i koordynatorka zespołu")]
    [InlineData("en", "Company owner and team coordinator")]
    [InlineData("uk", "Власниця компанії та координаторка команди")]
    public void DorotaDescriptionClarifiesCompanyOwnership(string language, string expected)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.StartsWith(expected, resources.GetString("AboutDorotaDescription", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Guru diagnozy i terapii sensorycznej")]
    [InlineData("en", "Sensory assessment and therapy guru")]
    [InlineData("uk", "Гуру діагностики та сенсорної терапії")]
    public void JoannaRoleIsLocalized(string language, string expected)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("AboutJoannaRole", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Chrupka, Żelka, Delicja, Pina, Colada, Sofijka, Wafelek, Nutalla, Krotka, Carmela, Drops, Oreos, Tina i Truskawka.")]
    [InlineData("en", "Chrupka, Żelka, Delicja, Pina, Colada, Sofijka, Wafelek, Nutalla, Krotka, Carmela, Drops, Oreos, Tina, and Truskawka.")]
    [InlineData("uk", "Chrupka, Żelka, Delicja, Pina, Colada, Sofijka, Wafelek, Nutalla, Krotka, Carmela, Drops, Oreos, Tina і Truskawka.")]
    public void PetNamesRemainUnchangedAcrossLocales(string language, string expected)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("AboutPetsNames", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Dwa psy, dwa koty i chomik razem")]
    [InlineData("en", "Two dogs, two cats, and a hamster together")]
    [InlineData("uk", "Дві собаки, два коти й хом’як разом")]
    public void PetsImageAltAccuratelyDescribesTheIllustration(string language, string expected)
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(expected, resources.GetString("AboutPetsImageAlt", CultureInfo.GetCultureInfo(language)));
    }

    [Fact]
    public void AboutPageIsPublicAndHasItsOwnRoute()
    {
        Assert.Contains(typeof(AboutPage).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>(),
            route => route.Template == "/about");
        Assert.NotEmpty(typeof(AboutPage).GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
    }
}
