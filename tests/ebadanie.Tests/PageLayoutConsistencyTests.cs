using System.Text.RegularExpressions;
using Xunit;

namespace Ebadanie.Tests;

public sealed class PageLayoutConsistencyTests
{
    [Fact]
    public void PublicPagesShareAppPageContainer()
    {
        var root = FindRepositoryRoot();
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

        Assert.All(pages, path =>
            Assert.Matches("<main class=\"app-page(?: [^\"]+)?\"", File.ReadAllText(path)));
    }

    [Fact]
    public void Eval360PagesArePublicAndUseHeroLayout()
    {
        var root = FindRepositoryRoot();
        var eval360Pages = new[]
        {
            Path.Combine(root, "Features", "Eval360", "Eval360Home.razor"),
            Path.Combine(root, "Features", "Eval360", "RatingLevels", "RatingLevelsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Competencies", "CompetenciesAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Departments", "DepartmentsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Relations", "RelationsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Participants", "ParticipantsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Invitations", "InvitationsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Reports", "ReportsAdmin.razor"),
            Path.Combine(root, "Features", "Eval360", "Portal", "EvaluatorPortalEntry.razor"),
            Path.Combine(root, "Features", "Eval360", "Portal", "EvaluatorSurveys.razor"),
            Path.Combine(root, "Features", "Eval360", "Portal", "EvaluationSurveyForm.razor")
        };

        Assert.All(eval360Pages, path =>
        {
            var content = File.ReadAllText(path);
            Assert.Contains("@attribute [AllowAnonymous]", content);
            Assert.Contains("app-page-hero eval360-hero", content);
        });
    }

    [Fact]
    public void HeaderKeepsLogoutAntiforgeryAndSameTabSignIn()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("<form method=\"post\" action=\"Account/Logout\" class=\"header-auth-form\">", layout);
        Assert.Contains("<AntiforgeryToken />", layout);
        Assert.Contains("href=\"@LoginUrl\" data-enhance-nav=\"false\" target=\"_self\"", layout);
    }

    [Fact]
    public void PlanningRequiresConfirmationBeforeResendingCompletedInvitation()
    {
        var root = FindRepositoryRoot();
        var page = File.ReadAllText(Path.Combine(root, "Features", "MindColors", "Planning", "Planning.razor"));
        Assert.Contains("if (row.CompletedTicks is not null)", page);
        Assert.Contains("Dialog.Confirm(L[\"PlanningCorrectionConfirm\"]", page);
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
