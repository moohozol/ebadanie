using System.Globalization;
using System.Resources;
using Xunit;

namespace Ebadanie.Tests;

public sealed class DailyWelcomeDialogTests
{
    [Theory]
    [InlineData("pl", "Serwis używa technicznych plików cookie.")]
    [InlineData("en", "The service uses technical cookies.")]
    [InlineData("uk", "Сервіс використовує технічні файли cookie.")]
    public void ProvidesLocalizedWelcomeAndAccurateCookieDisclosure(string language, string expectedCookieDetails)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo(language);
        var resourceNames = new[]
        {
            "AdventTitle",
            "DailyWelcomeTitle",
            "DailyWelcomeIntro",
            "DailyWelcomeCookieHeading",
            "DailyWelcomeCookieDetails",
            "DailyWelcomeStorageNotice",
            "DailyWelcomeNoConsent",
            "DailyWelcomeNavigationLabel",
            "DailyWelcomeCalendarLink",
            "DailyWelcomeSurveyLink",
            "DailyWelcomeHomeLink"
        };

        foreach (var resourceName in resourceNames)
        {
            Assert.False(string.IsNullOrWhiteSpace(resources.GetString(resourceName, culture)));
        }

        var cookieDetails = resources.GetString("DailyWelcomeCookieDetails", culture)!;
        Assert.Equal(expectedCookieDetails, cookieDetails);
        Assert.DoesNotContain("MindColorsTheme", cookieDetails);
        Assert.DoesNotContain(".AspNetCore.", cookieDetails);
    }

    [Fact]
    public void DoesNotRequestCookieAcknowledgmentWhenNoSeparateAcknowledgmentActionExists()
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var keys = new[]
        {
            "DailyWelcomeAcknowledgeButton",
            "DailyWelcomeShowCookieInfo",
            "DailyWelcomeHideCookieInfo",
            "DailyWelcomeAcknowledgmentSaved",
            "DailyWelcomeAcknowledgmentError"
        };

        foreach (var key in keys)
        {
            Assert.Null(resources.GetString(key, CultureInfo.GetCultureInfo("pl")));
            Assert.Null(resources.GetString(key, CultureInfo.GetCultureInfo("en")));
            Assert.Null(resources.GetString(key, CultureInfo.GetCultureInfo("uk")));
        }

        var navigationDisclosure = resources.GetString("DailyWelcomeNoConsent", CultureInfo.GetCultureInfo("pl"))!;
        Assert.Contains("nie zapisuje potwierdzenia", navigationDisclosure, StringComparison.OrdinalIgnoreCase);
    }
}
