using System.Globalization;
using System.Net;
using System.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using ContactPage = MindColors.Components.Pages.Contact;

namespace MindColors.Tests;

public sealed class ContactPageTests
{
    [Theory]
    [InlineData("pl", "Kontakt", "Masz pytanie? Napisz do nas lub zadzwoń.", "Ludzie i zwierzaki")]
    [InlineData("en", "Contact", "Have a question? Write to us or give us a call.", "People and pets")]
    [InlineData("uk", "Контакт", "Маєте запитання? Напишіть нам або зателефонуйте.", "Люди та улюбленці")]
    public async Task ContactPageRendersLocalizedContentAndContactLinks(string language, string title, string lead, string aboutLabel)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<ContactPage>()).ToHtmlString()));

            Assert.Contains(title, html);
            Assert.Contains(lead, html);
            Assert.DoesNotContain("mailto:", html);
            Assert.Contains("action=\"contact/send\"", html);
            Assert.Contains("name=\"Name\"", html);
            Assert.Contains("name=\"Email\"", html);
            Assert.Contains("name=\"Message\"", html);
            Assert.Matches("<a class=\"app-link-button\" href=\"tel:\\+480577120900\"[^>]*>\\+480577120900</a>", html);
            Assert.Contains("src=\"images/contact-hero.png\"", html);

            var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
            Assert.Equal(aboutLabel, resources.GetString("SidebarAboutPage", CultureInfo.GetCultureInfo(language)));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void ContactPageIsPublicAndHasItsOwnRoute()
    {
        Assert.Contains(typeof(ContactPage).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>(),
            route => route.Template == "/contact");
        Assert.NotEmpty(typeof(ContactPage).GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
    }

    [Fact]
    public void SidebarKeepsAboutAndContactUnderMeetTheTeam()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        Assert.Matches(
            "(?s)<RadzenPanelMenuItem Text=\"@\\(L\\[\"SidebarAbout\"\\]\\)\"[^>]*>\\s*" +
            "<RadzenPanelMenuItem Text=\"@\\(L\\[\"SidebarAboutPage\"\\]\\)\" Path=\"about\"[^>]*/>\\s*" +
            "<RadzenPanelMenuItem Text=\"@\\(L\\[\"ContactTitle\"\\]\\)\" Path=\"contact\"[^>]*/>\\s*</RadzenPanelMenuItem>",
            layout);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ebadanie.csproj")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }
}
