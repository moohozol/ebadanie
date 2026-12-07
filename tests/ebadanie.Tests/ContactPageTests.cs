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
using ContactPage = Ebadanie.Components.Pages.Contact;

namespace Ebadanie.Tests;

public sealed class ContactPageTests
{
    [Theory]
    [InlineData("pl", "Kontakt", "Masz pytanie? Napisz do nas.", "Wolisz porozmawiać? Zadzwoń pod numer:", "Ludzie i zwierzaki")]
    [InlineData("en", "Contact", "Have a question? Write to us.", "Prefer to talk? Call us on:", "People and pets")]
    [InlineData("uk", "Контакт", "Маєте запитання? Напишіть нам.", "Бажаєте поговорити? Зателефонуйте за номером:", "Люди та улюбленці")]
    public async Task ContactPageRendersLocalizedContentAndContactLinks(string language, string title, string lead, string phoneLead, string aboutLabel)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization()
                .AddSingleton<IJSRuntime, StaticRenderJsRuntime>().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<ContactPage>()).ToHtmlString()));

            Assert.Contains(title, html);
            Assert.DoesNotContain(lead, html);
            Assert.Contains(phoneLead, html);
            Assert.DoesNotContain("mailto:", html);
            Assert.Matches("(?s)<header class=\"app-page-hero contact-hero\"[^>]*>.*<form method=\"post\" action=\"contact/send\"[^>]*>.*</form>.*src=\"images/contact-hero.png\".*tel:\\+480577120900.*</header>", html);
            Assert.Contains("action=\"contact/send\"", html);
            Assert.Contains("name=\"Name\"", html);
            Assert.Contains("name=\"Email\"", html);
            Assert.Contains("name=\"Message\"", html);
            Assert.Contains("name=\"Website\"", html);
            Assert.Contains("for=\"contact-name\"", html);
            Assert.Contains("for=\"contact-email\"", html);
            Assert.Contains("for=\"contact-message\"", html);
            Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(html, "class=\"contact-field app-form-field\"").Count);
            Assert.Matches("<input[^>]*type=\"email\"[^>]*>", html);
            Assert.Contains("maxlength=\"100\"", html);
            Assert.Contains("maxlength=\"254\"", html);
            Assert.Contains("maxlength=\"4000\"", html);
            Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(html, @"\srequired(?:=""required"")?(?=[\s>])").Count);
            Assert.Contains("rz-button", html);
            Assert.Matches("<a class=\"app-link-button\" href=\"tel:\\+480577120900\"[^>]*>\\+480577120900</a>", html);
            Assert.Contains("src=\"images/contact-hero.png\"", html);

            var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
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
            "(?s)<RadzenPanelMenuItem Text=\"@\\(L\\[\"SidebarAbout\"\\]\\)\"[^>]*@bind-Expanded=\"@aboutExpanded\">\\s*" +
            "@if \\(aboutExpanded\\)\\s*\\{\\s*" +
            "<RadzenPanelMenuItem Text=\"@\\(L\\[\"SidebarAboutPage\"\\]\\)\" Path=\"about\"[^>]*/>\\s*" +
            "<RadzenPanelMenuItem Text=\"@\\(L\\[\"ContactTitle\"\\]\\)\" Path=\"contact\"[^>]*/>\\s*\\}\\s*</RadzenPanelMenuItem>",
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
