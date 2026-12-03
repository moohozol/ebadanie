using System.Text.RegularExpressions;
using Xunit;

namespace Ebadanie.Tests;

public sealed class PageLayoutConsistencyTests
{
    [Fact]
    public void PublicPagesShareAContentWidthAndStartingSpacing()
    {
        var root = FindRepositoryRoot();
        var styles = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        var pages = new[]
        {
            Path.Combine(root, "Components", "Pages", "Index.razor"),
            Path.Combine(root, "Components", "Pages", "About.razor"),
            Path.Combine(root, "Components", "Pages", "Contact.razor"),
            Path.Combine(root, "Components", "Pages", "License.razor"),
            Path.Combine(root, "Components", "Pages", "NotFound.razor"),
            Path.Combine(root, "Features", "MindColors", "SurveyIntroduction.razor"),
            Path.Combine(root, "Features", "MindColors", "Survey.razor"),
            Path.Combine(root, "Features", "MindColors", "SurveyReport.razor"),
            Path.Combine(root, "Features", "MindColors", "SurveyReportOpen.razor")
        };

        Assert.Contains("--app-page-max-width: 1080px", styles);
        Assert.Contains(".app-page {", styles);
        Assert.Contains("max-width: var(--app-page-max-width)", styles);
        Assert.Contains("padding: 1rem 0 3rem", styles);
        Assert.Contains("rz-pt-4 rz-pb-4", layout);
        Assert.DoesNotContain("rz-pt-xl-12", layout);
        Assert.All(pages, path =>
            Assert.Matches("<main class=\"app-page(?: [^\"]+)?\"", File.ReadAllText(path)));
    }

    [Fact]
    public void SharedHeroAndLinkStylesKeepPagePatternsConsistent()
    {
        var root = FindRepositoryRoot();
        var styles = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));
        var introductionStyles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyIntroduction.razor.css"));
        var reportStyles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyReport.razor.css"));
        var desktopHero = Regex.Match(
            styles,
            @"(?s)@media \(min-width: 768px\)\s*\{\s*\.app-page-hero\s*\{([^}]*)\}");

        Assert.True(desktopHero.Success);
        Assert.Contains("grid-template-columns: minmax(0, 1fr) minmax(0, 1fr)", desktopHero.Groups[1].Value);
        Assert.Contains("padding-bottom: 2.5rem", styles);
        Assert.Contains(".app-link-button {", styles);
        Assert.Contains(".app-link-button:focus-visible", styles);
        Assert.Contains("grid-template-columns: minmax(0, 1fr) minmax(0, 3fr)", introductionStyles);
        Assert.Contains("grid-template-columns: minmax(0, 1fr) minmax(0, 3fr)", reportStyles);
    }

    [Fact]
    public void SidebarFooterUsesTheProjectAssemblyVersion()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("ebadanie.com v{ApplicationVersion.Current}", layout);
        Assert.Equal("1.0.24", Ebadanie.ApplicationVersion.Current);
    }

    [Fact]
    public void ReportScriptUsesFingerprintedAssetUrl()
    {
        var root = FindRepositoryRoot();
        var app = File.ReadAllText(Path.Combine(root, "Components", "App.razor"));

        Assert.Contains("<script src=\"@Assets[\"js/report-access.js\"]\"></script>", app);
    }

    [Fact]
    public void SidebarBrandIsAnAccessibleHomeLink()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        var app = File.ReadAllText(Path.Combine(root, "Components", "App.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));

        Assert.Matches("(?s)<a class=\"sidebar-brand\" href=\"/\" aria-label=\"@L\\[\"Home\"\\]\">.*?sidebar-brand-icon.*?sidebar-brand-name.*?</a>", layout);
        Assert.Contains("href=\"@Assets[\"css/site.css\"]\"", app);
        Assert.Matches(@"(?s)\.sidebar-brand\s*\{[^}]*text-decoration:\s*none;", styles);
        Assert.Matches(@"(?s)\.sidebar-brand:hover,\s*\.sidebar-brand:focus\s*\{[^}]*text-decoration:\s*none;", styles);
        Assert.Contains(".sidebar-brand:focus-visible", styles);
    }

    [Fact]
    public void HeaderKeepsLogoutProtectionAndVisibleKeyboardFocus()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));

        Assert.Contains("<form method=\"post\" action=\"Account/Logout\" class=\"header-auth-form\">", layout);
        Assert.Contains("<AntiforgeryToken />", layout);
        Assert.Contains(".app-link-button:focus-visible", styles);
        Assert.Contains(".header-auth-button::after", styles);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "wwwroot", "css", "site.css")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }
}
