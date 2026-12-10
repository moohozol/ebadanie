using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Ebadanie.Tests;

public sealed class PageLayoutConsistencyTests
{
    [Fact]
    public void CompletedInvitationCanBeSentAgainOnlyAfterConfirmation()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor"));
        Assert.Contains("disabled=\"@_busy\" @onclick=\"() => Send(row)\"", page);
        Assert.Contains("if (row.CompletedTicks is not null)", page);
        Assert.Contains("Dialog.Confirm(L[\"PlanningCorrectionConfirm\"]", page);
        Assert.Contains("if (!confirmedCorrection) return;", page);
        Assert.Contains("GetInvitationAsync(user, row.Id, confirmedCorrection)", page);
    }

    [Fact]
    public void PlannedReportPrintNoteHasSpacingBelowPdfButtonAtAllWidths()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyReport.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyReport.razor.css"));
        Assert.Matches(@"(?s)@onclick=""ExportPdf"".*?@if \(FlowState\.PlannedReportId is not null\).*?<p class=""survey-report-print-note"">@SharedL\[""PlanningReportPrint""\]</p>", page);
        Assert.Matches(@"(?s)\.survey-report-intro p\.survey-report-print-note\s*\{\s*margin-top:\s*1rem;\s*\}", styles);
        Assert.DoesNotMatch(@"(?s)@media[^{]*\{[^}]*\.survey-report-intro p\.survey-report-print-note", styles);
    }

    [Fact]
    public void InvitationStartUsesSharedButtonWithNativeButtonStates()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Invitation.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Invitation.razor.css"));
        Assert.Contains("class=\"app-link-button invitation-start\" type=\"button\" disabled=\"@_starting\" @onclick=\"Start\"", page);
        Assert.Matches(@"(?s)\.invitation-start\s*\{[^}]*border:\s*0;[^}]*cursor:\s*pointer;", styles);
        Assert.Matches(@"(?s)\.invitation-start:disabled\s*\{[^}]*opacity:\s*\.5;[^}]*cursor:\s*not-allowed;", styles);
    }

    [Fact]
    public void InvitationCancellationUsesAccessibleDangerButtonAndConfirmation()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Survey.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Survey.razor.css"));
        Assert.Contains("class=\"app-link-button survey-cancel-invitation\" @onclick=\"CancelInvitation\"", page);
        Assert.Contains("await Dialog.Confirm(SharedL[\"InvitationSurveyCancelConfirm\"]", page);
        Assert.Contains("== true)", page);
        Assert.Contains("Navigation.NavigateTo(\"/mindcolors\", forceLoad: true)", page);
        Assert.Matches(@"(?s)\.survey-cancel-invitation\s*\{[^}]*max-width:\s*100%;[^}]*margin-top:\s*1rem;[^}]*color:\s*#fff;[^}]*background:\s*#b42318;", styles);
        Assert.Contains(".survey-cancel-invitation:hover,", styles);
        Assert.Contains(".survey-cancel-invitation:focus", styles);
    }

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
    public void PlanningAndHomeHeroHeadingsUseTheSameTypography()
    {
        var root = FindRepositoryRoot();
        var sharedStyles = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));
        var home = File.ReadAllText(Path.Combine(root, "Components", "Pages", "Index.razor"));
        var planning = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor"));
        var homeStyles = File.ReadAllText(Path.Combine(root, "Components", "Pages", "Index.razor.css"));
        var planningStyles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor.css"));
        var heading = Regex.Match(sharedStyles, @"(?s)\.app-page-hero h1\s*\{([^}]*)\}");

        Assert.Contains("app-page-hero home-hero", home);
        Assert.Contains("app-page-hero planning-hero", planning);
        Assert.True(heading.Success);
        Assert.Contains("font-family: var(--app-heading-font-family)", heading.Groups[1].Value);
        Assert.Contains("font-size: var(--app-hero-heading-size)", heading.Groups[1].Value);
        Assert.Contains("font-weight: var(--app-hero-heading-weight)", heading.Groups[1].Value);
        Assert.Contains("line-height: var(--app-hero-heading-line-height)", heading.Groups[1].Value);
        Assert.DoesNotMatch(@"\.home-hero\s+h1\s*\{", homeStyles);
        Assert.DoesNotMatch(@"\.planning-hero\s+h1\s*\{", planningStyles);
    }

    [Fact]
    public void PlanningHeroUsesHomeImageFirstDesktopLayoutAndMobileStack()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor.css"));
        var shared = File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css"));
        var desktop = Regex.Match(styles, @"(?s)@media \(min-width: 768px\)\s*\{\s*\.planning-hero img\s*\{([^}]*)\}\s*\.planning-hero-content\s*\{([^}]*)\}");

        Assert.Contains("class=\"planning-hero-content\"", page);
        Assert.True(page.IndexOf("planning-hero-content", StringComparison.Ordinal) <
                    page.IndexOf("images/planning-hero.png", StringComparison.Ordinal));
        Assert.True(desktop.Success);
        Assert.Contains("grid-column: 1", desktop.Groups[1].Value);
        Assert.Contains("grid-column: 2", desktop.Groups[2].Value);
        Assert.Contains("grid-row: 1", desktop.Groups[1].Value);
        Assert.Contains("grid-row: 1", desktop.Groups[2].Value);
        Assert.Matches(@"(?s)\.app-page-hero\s*\{[^}]*grid-template-columns:\s*minmax\(0,\s*1fr\);", shared);
    }

    [Fact]
    public void PlanningControlsAndGridUseSharedRadiiAndResponsiveSearch()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor.css"));

        Assert.Contains("class=\"planning-status-filter\"", page);
        Assert.Contains("class=\"planning-search-filter\"", page);
        Assert.Matches(@"(?s)\.planning-search-filter\s*\{[^}]*flex:\s*1 1 20rem;", styles);
        Assert.Matches(@"(?s)\.planning-search-filter ::deep \.planning-search\s*\{[^}]*flex:\s*1 1 0;", styles);
        Assert.Matches(@"(?s)@media \(max-width: 575px\).*?\.planning-search-filter ::deep \.planning-search\s*\{[^}]*width:\s*100%;", styles);
        Assert.Matches(@"(?s)\.planning-page ::deep \.rz-textbox,.*?\.planning-page ::deep \.rz-dropdown,.*?\.planning-page ::deep \.rz-data-grid\s*\{[^}]*border-radius:\s*var\(--app-radius-medium", styles);
        Assert.Contains(".planning-page ::deep .rz-data-grid-data", styles);
        Assert.Contains(".planning-page ::deep .rz-textbox:not(:disabled):hover", styles);
        Assert.Contains(".planning-page ::deep .rz-textbox:focus-visible", styles);
        Assert.Contains("var(--app-focus-ring)", styles);
        Assert.Contains("var(--app-status-danger)", styles);
        Assert.Contains("var(--app-status-warning)", styles);
        Assert.Contains("var(--app-status-success)", styles);
        Assert.Contains("aria-hidden=\"true\"", page);
    }

    [Fact]
    public void ReportReflectionUsesTheFullAvailableWidth()
    {
        var root = FindRepositoryRoot();
        var styles = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyReport.razor.css"));
        var section = Regex.Match(styles, @"(?s)\.survey-report-reflection\s*\{([^}]*)\}");
        var paragraphs = Regex.Match(styles, @"(?s)\.survey-report-reflection p\s*\{([^}]*)\}");

        Assert.True(section.Success);
        Assert.Contains("box-sizing: border-box", section.Groups[1].Value);
        Assert.Contains("width: 100%", section.Groups[1].Value);
        Assert.True(paragraphs.Success);
        Assert.Contains("box-sizing: border-box", paragraphs.Groups[1].Value);
        Assert.Contains("width: 100%", paragraphs.Groups[1].Value);
        Assert.Contains("max-width: none", paragraphs.Groups[1].Value);
        Assert.Contains("line-height: 1.65", paragraphs.Groups[1].Value);
    }

    [Fact]
    public void HomepageStacksCalendarFirstWithTreeArtworkAndReadableCopy()
    {
        var root = FindRepositoryRoot();
        var home = File.ReadAllText(Path.Combine(root, "Components", "Pages", "Index.razor"));
        var styles = File.ReadAllText(Path.Combine(root, "Components", "Pages", "Index.razor.css"));
        var calendarImage = home.IndexOf("src=\"images/advent-tree.png\"", StringComparison.Ordinal);
        var calendarTitle = home.IndexOf("@L[\"AdventTitle\"]", StringComparison.Ordinal);
        var surveyTitle = home.IndexOf("@L[\"HomeSurveyTitle\"]", StringComparison.Ordinal);
        var cardGrid = Regex.Match(styles, @"(?s)\.home-questionnaire-grid\s*\{([^}]*)\}");

        Assert.True(calendarImage >= 0 && calendarImage < calendarTitle);
        Assert.True(calendarTitle >= 0 && calendarTitle < surveyTitle);
        Assert.True(cardGrid.Success);
        Assert.Contains("grid-template-columns: minmax(0, 1fr)", cardGrid.Groups[1].Value);
    }

    [Fact]
    public void DevelopmentWelcomeUsesSessionStorageWhileProductionKeepsDailyStorage()
    {
        var root = FindRepositoryRoot();
        var startup = File.ReadAllText(Path.Combine(root, "Components", "Layout", "DailyWelcomeStartup.razor"));
        var script = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "daily-welcome.js"));
        var developmentBranch = Regex.Match(script, @"(?s)if \(isDevelopment\)\s*\{(.*?)\n\s*\}");

        Assert.Contains("Environment.IsDevelopment()", startup);
        Assert.Contains("ebadanieDailyWelcome.shouldShow", startup);
        Assert.True(developmentBranch.Success);
        Assert.Contains("window.sessionStorage", developmentBranch.Groups[1].Value);
        Assert.DoesNotContain("window.localStorage", developmentBranch.Groups[1].Value);
        Assert.Contains("window.localStorage.getItem(key) === today", script);
        Assert.Contains("window.localStorage.setItem(key, today)", script);
    }

    [Fact]
    public void SidebarFooterUsesTheProjectAssemblyVersion()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("ebadanie.com v{ApplicationVersion.Current}", layout);
        var project = XDocument.Load(Path.Combine(root, "ebadanie.csproj"));
        var version = Assert.Single(project.Descendants("Version")).Value;
        Assert.Equal(version, Ebadanie.ApplicationVersion.Current);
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

    [Fact]
    public void HeaderLoginUsesTheCurrentTabWithoutChangingIntentionalExternalTargets()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        var license = File.ReadAllText(Path.Combine(root, "Components", "Pages", "License.razor"));
        var introduction = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "SurveyIntroduction.razor"));

        Assert.Contains(
            "href=\"@LoginUrl\" data-enhance-nav=\"false\" target=\"_self\"",
            layout);
        Assert.Contains("LoginNavigation.GetUrl(NavigationManager)", File.ReadAllText(
            Path.Combine(root, "Components", "Layout", "MainLayout.razor.cs")));
        Assert.Contains("target=\"_blank\" rel=\"noopener noreferrer\"", license);
        Assert.Contains("target=\"_blank\" rel=\"noopener noreferrer\"", introduction);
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
