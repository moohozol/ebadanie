using System.Globalization;
using System.Net;
using System.Resources;
using System.Text.RegularExpressions;
using Ebadanie.Features.InterpersonalCommunication;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using ExercisesPage = Ebadanie.Features.InterpersonalCommunication.Exercises;
using GoalsPage = Ebadanie.Features.InterpersonalCommunication.Goals;
using HandbookPage = Ebadanie.Features.InterpersonalCommunication.Handbook;
using LandingPage = Ebadanie.Features.InterpersonalCommunication.Landing;
using ProgramPage = Ebadanie.Features.InterpersonalCommunication.Program;
using PricingPage = Ebadanie.Features.InterpersonalCommunication.Pricing;
using PurchasePage = Ebadanie.Features.InterpersonalCommunication.Purchase;

namespace Ebadanie.Tests;

internal static class CommunicationTestContent
{
    public static CommunicationContentProvider Provider { get; } = new(
        Path.Combine(AppContext.BaseDirectory, "Features", "InterpersonalCommunication", "Data"));
}

public sealed class InterpersonalCommunicationPageTests
{
    [Theory]
    [InlineData("pl", "Komunikacja interpersonalna", "Cele szkolenia", "Program warsztatu", "Podręcznik", "Ćwiczenia / warsztat", "Kup szkolenie", "Cennik", "Wszystkie materiały dostępne na tej stronie są bezpłatne i mogą być wykorzystywane zarówno prywatnie, jak i komercyjnie.", "3000 PLN netto za 3 godziny zegarowe", "Wycena indywidualna")]
    [InlineData("en", "Interpersonal communication", "Training objectives", "Workshop agenda", "Handbook", "Exercises / workshop", "Purchase training", "Pricing", "All materials on this site are free for both private and commercial use.", "3000 PLN net for 3 clock hours", "Custom quote")]
    [InlineData("uk", "Міжособистісна комунікація", "Цілі навчання", "Програма воркшопу", "Посібник", "Вправи / воркшоп", "Купити навчання", "Ціни", "Усі матеріали, доступні на цьому сайті, є безкоштовними й можуть використовуватися як у приватних, так і в комерційних цілях.", "3000 PLN нетто за 3 години", "Індивідуальна цінова пропозиція")]
    public async Task AllPagesRenderLocalizedHeroesAndRequestedContent(
        string language,
        string landingTitle,
        string goalsTitle,
        string programTitle,
        string handbookTitle,
        string exercisesTitle,
        string purchaseTitle,
        string pricingTitle,
        string freeStatement,
        string workshopPrice,
        string feedbackPrice)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddSingleton(CommunicationTestContent.Provider)
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var landing = await RenderAsync<LandingPage>(renderer);
            var goals = await RenderAsync<GoalsPage>(renderer);
            var program = await RenderAsync<ProgramPage>(renderer);
            var handbook = await RenderAsync<HandbookPage>(renderer);
            var exercises = await RenderAsync<ExercisesPage>(renderer);
            var purchase = await RenderAsync<PurchasePage>(renderer);
            var pricing = await RenderAsync<PricingPage>(renderer);

            Assert.Contains(landingTitle, landing);
            Assert.Contains(goalsTitle, goals);
            Assert.Contains(programTitle, program);
            Assert.Contains(handbookTitle, handbook);
            Assert.Contains(exercisesTitle, exercises);
            Assert.Contains(purchaseTitle, purchase);
            Assert.Contains(pricingTitle, pricing);
            Assert.Contains("0:00–0:10", program);
            Assert.Contains("2:40–3:00", program);
            Assert.Equal(9, exercises.Split("communication-exercise-card", StringSplitOptions.None).Length - 1);
            Assert.Equal(10, exercises.Split("class=\"communication-thumbnail\"", StringSplitOptions.None).Length - 1);
            Assert.Equal(10, exercises.Split("loading=\"lazy\"", StringSplitOptions.None).Length - 1);
            Assert.Equal(10, exercises.Split("decoding=\"async\"", StringSplitOptions.None).Length - 1);
            Assert.Contains("class=\"communication-surface communication-safety app-glass-surface\"", exercises);
            Assert.Contains("class=\"communication-safety-copy\"", exercises);
            Assert.Contains("class=\"communication-exercise-copy\"", exercises);
            Assert.Contains(freeStatement, pricing);
            Assert.Contains(workshopPrice, pricing);
            Assert.Contains(feedbackPrice, pricing);
            Assert.Contains("2008", pricing);
            Assert.Contains("mindcolors/interpersonal-communication/pricing", purchase);

            foreach (var page in new[] { landing, goals, program, handbook, exercises, purchase, pricing })
            {
                Assert.Contains("class=\"app-page communication-page\"", page);
                Assert.Contains("class=\"app-page-hero communication-hero\"", page);
                Assert.Matches("class=\"communication-hero-image\" src=\"images/communication-[^\"]+\\.webp\" width=\"1200\" height=\"800\" alt=\"[^\"]+\"", page);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void MenuKeepsMindColorsParentAndNestsCommunicationPages()
    {
        var root = FindRepositoryRoot();
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));
        var mindColorsStart = layout.IndexOf("<RadzenPanelMenuItem Text=\"@(L[\"SidebarMindColors\"])", StringComparison.Ordinal);
        var communicationStart = layout.IndexOf(@"<RadzenPanelMenuItem Text=""@L[""SidebarInterpersonalCommunication""]", mindColorsStart, StringComparison.Ordinal);
        var communicationEnd = layout.IndexOf("</RadzenPanelMenuItem>", communicationStart, StringComparison.Ordinal);

        Assert.True(mindColorsStart >= 0);
        Assert.True(communicationStart > mindColorsStart);
        Assert.True(communicationEnd > communicationStart);
        Assert.Contains("@bind-Expanded=\"@communicationExpanded\"", layout);
        Assert.Contains("private bool communicationExpanded;", File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor.cs")));
        Assert.Contains(@"Text=""@L[""SidebarCommunicationWorkshop""]", layout);
        Assert.Matches(@"(?s)@bind-Expanded=""@communicationExpanded"".*?@if \(communicationExpanded\)", layout);
        var communicationBlock = layout[communicationStart..(communicationEnd + "</RadzenPanelMenuItem>".Length)];
        Assert.Equal(7, communicationBlock.Split("<RadzenPanelMenuItem Text=", StringSplitOptions.None).Length - 1);
        foreach (var path in new[]
        {
            "mindcolors/interpersonal-communication/goals",
            "mindcolors/interpersonal-communication/program",
            "mindcolors/interpersonal-communication/handbook",
            "mindcolors/interpersonal-communication/exercises",
            "mindcolors/interpersonal-communication/purchase",
            "mindcolors/interpersonal-communication/pricing"
        })
        {
            Assert.Contains($"Path=\"{path}\"", communicationBlock);
        }
    }

    [Fact]
    public async Task HandbookStaysWithinRequestedCharacterRange()
    {
        var content = await CommunicationTestContent.Provider.LoadAsync("pl");
        var text = string.Join(" ", content.Handbook.Blocks.Select(block => block.Text));

        Assert.InRange(text.Length, 5_000, 8_000);
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task ContentFilesKeepMatchingStructureAndSafeguards(string language)
    {
        var content = await CommunicationTestContent.Provider.LoadAsync(language);
        var exercises = content.Exercises.ProgramExercises.Concat(content.Exercises.AdditionalExercises).ToArray();

        Assert.Equal(6, content.Landing.Cards.Count);
        Assert.Equal(6, content.Goals.Results.Count);
        Assert.Equal(10, content.Program.Timeline.Count);
        Assert.Equal(9, exercises.Length);
        Assert.Contains(language == "uk" ? "приватних" : language == "en" ? "private" : "prywatnie", content.Pricing.MaterialsStatement);
        Assert.Contains("2008", content.Pricing.WorkshopText);
        Assert.Contains("3000 PLN", content.Pricing.WorkshopPrice.Highlight);
        Assert.All(exercises, exercise =>
        {
            Assert.NotEmpty(exercise.Instructions);
            Assert.NotEmpty(exercise.DebriefQuestions);
            Assert.False(string.IsNullOrWhiteSpace(exercise.ThumbnailAlt));
        });
    }

    [Theory]
    [InlineData("pl", "Komunikacja interpersonalna", "Warsztat", "Cennik")]
    [InlineData("en", "Interpersonal communication", "Workshop", "Pricing")]
    [InlineData("uk", "Міжособистісна комунікація", "Воркшоп", "Ціни")]
    public void SidebarLabelsAreLocalized(string language, string communication, string workshop, string pricing)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        var culture = CultureInfo.GetCultureInfo(language);

        Assert.Equal(communication, resources.GetString("SidebarInterpersonalCommunication", culture));
        Assert.Equal(workshop, resources.GetString("SidebarCommunicationWorkshop", culture));
        Assert.Equal(pricing, resources.GetString("SidebarCommunicationPricing", culture));
        foreach (var key in new[]
        {
            "SidebarCommunicationGoals",
            "SidebarCommunicationProgram",
            "SidebarCommunicationHandbook",
            "SidebarCommunicationPurchase"
        })
        {
            Assert.False(string.IsNullOrWhiteSpace(resources.GetString(key, culture)), $"Missing {key} for {language}.");
        }
    }

    [Fact]
    public void HandbookBodyUsesFullResponsiveContentWidthWithoutACharacterLimit()
    {
        var root = FindRepositoryRoot();
        var styles = File.ReadAllText(Path.Combine(root, "Features", "InterpersonalCommunication", "CommunicationPageLayout.razor.css"));
        var prose = Regex.Match(styles, @"(?s)\.communication-content ::deep \.communication-prose\s*\{([^}]*)\}");

        Assert.True(prose.Success);
        Assert.Contains("width: 100%", prose.Groups[1].Value);
        Assert.Contains("box-sizing: border-box", prose.Groups[1].Value);
        Assert.DoesNotContain("max-width:", prose.Groups[1].Value);
        Assert.Contains("grid-template-columns: minmax(0, 1fr) minmax(0, 1fr)", File.ReadAllText(Path.Combine(root, "wwwroot", "css", "site.css")));
    }

    [Fact]
    public void WorkshopThumbnailsUseNarrowLeftColumnsAndTopAlignment()
    {
        var root = FindRepositoryRoot();
        var exerciseStyles = File.ReadAllText(Path.Combine(root, "Features", "InterpersonalCommunication", "CommunicationExercise.razor.css"));
        var sharedStyles = File.ReadAllText(Path.Combine(root, "Features", "InterpersonalCommunication", "CommunicationPageLayout.razor.css"));

        var card = Regex.Match(exerciseStyles, @"(?s)\.communication-exercise-card\s*\{([^}]*)\}");
        var safety = Regex.Match(sharedStyles, @"(?s)\.communication-content ::deep \.communication-safety\s*\{([^}]*)\}");
        var thumbnail = Regex.Match(sharedStyles, @"(?s)\.communication-content ::deep \.communication-thumbnail\s*\{([^}]*)\}");
        Assert.True(card.Success);
        Assert.True(safety.Success);
        Assert.True(thumbnail.Success);
        Assert.Contains("grid-template-columns: clamp(8.75rem, 16%, 10.625rem) minmax(0, 1fr)", card.Groups[1].Value);
        Assert.Contains("align-items: start", card.Groups[1].Value);
        Assert.Contains("grid-template-columns: clamp(8.75rem, 16%, 10.625rem) minmax(0, 1fr)", safety.Groups[1].Value);
        Assert.Contains("align-items: start", safety.Groups[1].Value);
        Assert.Contains("margin: 0", thumbnail.Groups[1].Value);
        Assert.DoesNotContain("margin: 0 auto", thumbnail.Groups[1].Value);
        Assert.Contains("@media (max-width: 575px)", exerciseStyles);
        Assert.Contains("grid-template-columns: clamp(5rem, 18vw, 6rem) minmax(0, 1fr)", exerciseStyles);
        Assert.Contains("@media (max-width: 575px)", sharedStyles);
        Assert.Contains("grid-template-columns: clamp(5rem, 18vw, 6rem) minmax(0, 1fr)", sharedStyles);
        Assert.Contains("@media (max-width: 360px)", exerciseStyles);
        Assert.Contains("@media (max-width: 360px)", sharedStyles);
    }

    private static async Task<string> RenderAsync<TComponent>(HtmlRenderer renderer)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TComponent>()).ToHtmlString());
        return WebUtility.HtmlDecode(html);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ebadanie.csproj")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Nie znaleziono katalogu repozytorium.");
    }
}
