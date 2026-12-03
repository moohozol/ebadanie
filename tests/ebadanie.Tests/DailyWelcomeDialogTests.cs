using System.Globalization;
using System.Resources;
using Xunit;

namespace Ebadanie.Tests;

public sealed class DailyWelcomeDialogTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void ProvidesLocalizedWelcomeAndAccurateCookieDisclosure(string language)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo(language);
        var resourceNames = new[]
        {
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
        Assert.Contains("MindColorsTheme", cookieDetails);
        Assert.Contains(".AspNetCore.Culture", cookieDetails);
        Assert.Contains(".AspNetCore.Cookies", cookieDetails);
    }
}
