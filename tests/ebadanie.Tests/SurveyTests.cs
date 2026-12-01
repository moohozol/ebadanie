using System.Globalization;
using System.Resources;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using MindColors.Features.MindColors;
using Xunit;

namespace MindColors.Tests;

public sealed class SurveyTests
{
    private static readonly string[][] ExpectedPolishRows =
    [
        ["konkurujący", "zorganizowany", "optymista", "wrażliwy na innych"],
        ["skuteczny", "przestrzega zasad", "sympatyczny", "uległy"],
        ["dominujący", "krytyczny", "inspirujący", "potrafi słuchać"],
        ["stanowczy", "obiektywny", "spontaniczny", "unika zmian"],
        ["ambitny", "systematyczny", "przekonujący", "wyrozumiały"],
        ["kontrolujący", "ostrożny", "otwarty", "ceni bezpieczeństwo"],
        ["nastawiony na wyniki", "dokładny", "szybko się nudzi", "wspierający"],
        ["niezależny", "perfekcjonista", "towarzyski", "taktowny"],
        ["panuje nad sytuacją", "lubi pracować samotnie", "ma poczucie humoru", "współpracujący"],
        ["rozwiązuje problemy", "pesymistyczny", "pomysłowy", "obowiązkowy"],
        ["szybko podejmuje decyzje", "logiczny", "ma intuicję", "opanowany"],
        ["lubi wyzwania", "prawdomówny", "entuzjastyczny", "ugodowy"],
        ["przywódca", "analityczny", "czarujący", "życzliwy"],
        ["lubi zwyciężać", "konsekwentny", "chaotyczny", "ma bliskich przyjaciół"],
        ["lubi ryzyko", "konkretny", "rozmowny", "unika konfliktów"]
    ];

    [Fact]
    public void PolishSourceMatchesTheCompleteWorkbookMatrix()
    {
        var definition = Load("pl");

        Assert.Equal(15, definition.Rows.Count);
        Assert.Equal(ExpectedPolishRows.Length, definition.Rows.Count);
        for (var rowIndex = 0; rowIndex < ExpectedPolishRows.Length; rowIndex++)
        {
            Assert.Equal(ExpectedPolishRows[rowIndex], definition.Rows[rowIndex].Traits.Select(trait => trait.Text));
            Assert.Equal(
                new[] { SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green },
                definition.Rows[rowIndex].Traits.Select(trait => trait.Color));
        }
    }

    [Fact]
    public void TranslationsUseTheSameStableTraitIdsAndColors()
    {
        var polish = Load("pl");
        foreach (var language in new[] { "en", "uk" })
        {
            var translation = Load(language);
            Assert.Equal(language, translation.Language);
            Assert.Equal(polish.Rows.Select(row => row.Id), translation.Rows.Select(row => row.Id));
            for (var rowIndex = 0; rowIndex < polish.Rows.Count; rowIndex++)
            {
                Assert.Equal(
                    polish.Rows[rowIndex].Traits.Select(trait => (trait.Id, trait.Color)),
                    translation.Rows[rowIndex].Traits.Select(trait => (trait.Id, trait.Color)));
                Assert.All(translation.Rows[rowIndex].Traits, trait => Assert.False(string.IsNullOrWhiteSpace(trait.Text)));
            }
        }
    }

    [Fact]
    public void AlphabetizerUsesEachTranslationAndPreservesTraitAssignments()
    {
        foreach (var language in new[] { "pl", "en", "uk" })
        {
            var definition = Load(language);
            var originalTraitIds = definition.Rows.Select(row => row.Traits.Select(trait => trait.Id).ToArray()).ToArray();
            var sorted = SurveyAlphabetizer.Apply(definition);
            var comparer = StringComparer.Create(CultureInfo.GetCultureInfo(language), ignoreCase: true);

            Assert.Equal(definition.Rows.Select(row => row.Id), sorted.Rows.Select(row => row.Id));
            for (var rowIndex = 0; rowIndex < definition.Rows.Count; rowIndex++)
            {
                var originalRow = definition.Rows[rowIndex];
                var sortedRow = sorted.Rows[rowIndex];
                Assert.Equal(
                    originalRow.Traits
                        .OrderBy(trait => trait.Text, comparer)
                        .ThenBy(trait => trait.Id, StringComparer.Ordinal)
                        .Select(trait => (trait.Id, trait.Color, trait.Text)),
                    sortedRow.Traits.Select(trait => (trait.Id, trait.Color, trait.Text)));
                Assert.Equal(
                    originalRow.Traits.OrderBy(trait => trait.Id, StringComparer.Ordinal)
                        .Select(trait => (trait.Id, trait.Color)),
                    sortedRow.Traits.OrderBy(trait => trait.Id, StringComparer.Ordinal)
                        .Select(trait => (trait.Id, trait.Color)));
                Assert.Equal(originalTraitIds[rowIndex], originalRow.Traits.Select(trait => trait.Id));
            }
        }
    }

    [Fact]
    public void TraitLabelsDoNotExposeColorNames()
    {
        var colorNames = new[]
        {
            "czerwony", "czerwona", "czerwone",
            "niebieski", "niebieska", "niebieskie",
            "żółty", "żółta", "żółte",
            "zielony", "zielona", "zielone",
            "red", "blue", "yellow", "green",
            "червоний", "червона", "червоне", "синій", "синя", "синє",
            "жовтий", "жовта", "жовте", "зелений", "зелена", "зелене"
        };

        foreach (var language in new[] { "pl", "en", "uk" })
        {
            foreach (var trait in Load(language).Rows.SelectMany(row => row.Traits))
            {
                var words = trait.Text
                    .ToLowerInvariant()
                    .Split([' ', '-', ',', '.', '\'', '’'], StringSplitOptions.RemoveEmptyEntries);
                Assert.DoesNotContain(words, word => colorNames.Contains(word, StringComparer.Ordinal));
            }
        }
    }

    [Fact]
    public void ApplicationConfigurationKeepsShufflingDisabledByDefault()
    {
        using var configuration = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "application.json")));

        Assert.False(configuration.RootElement.GetProperty("Survey").GetProperty("ShuffleOrder").GetBoolean());
    }

    [Fact]
    public void ResultRequiresEveryRowToBeRankedAndExplicitlyConfirmed()
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);

        Assert.Throws<InvalidOperationException>(() => session.CalculateResult());
        foreach (var row in definition.Rows)
        {
            session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
        }

        Assert.Throws<InvalidOperationException>(() => session.CalculateResult());
        session.ConfirmRow(definition.Rows[0].Id);
        Assert.Throws<InvalidOperationException>(() => session.CalculateResult());
        foreach (var row in definition.Rows.Skip(1))
        {
            session.ConfirmRow(row.Id);
        }

        Assert.NotNull(session.CalculateResult());
    }

    [Fact]
    public void EditingARankingAfterConfirmationRequiresConfirmationAgain()
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);
        var row = definition.Rows[0];
        var originalRanking = row.Traits.Select(trait => trait.Id).ToArray();

        session.SetRanking(row.Id, originalRanking);
        session.ConfirmRow(row.Id);
        Assert.True(session.GetAnswer(row.Id).IsConfirmed);

        session.SetRanking(row.Id, originalRanking.Reverse().ToArray());

        Assert.False(session.GetAnswer(row.Id).IsConfirmed);
        Assert.Throws<InvalidOperationException>(() => session.CalculateResult());
        session.ConfirmRow(row.Id);
        Assert.True(session.GetAnswer(row.Id).IsConfirmed);
    }

    [Fact]
    public void RankingMustContainEveryTraitExactlyOnce()
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);
        var row = definition.Rows[0];

        Assert.Throws<ArgumentException>(() => session.SetRanking(
            row.Id,
            [row.Traits[0].Id, row.Traits[0].Id, row.Traits[2].Id, row.Traits[3].Id]));
        Assert.Throws<ArgumentException>(() => session.SetRanking(row.Id, [row.Traits[0].Id]));
    }

    [Theory]
    [InlineData(20, SurveyScoreLevel.Low)]
    [InlineData(21, SurveyScoreLevel.Medium)]
    [InlineData(39, SurveyScoreLevel.Medium)]
    [InlineData(40, SurveyScoreLevel.High)]
    public void ScoreLevelUsesUnroundedCalculatedPercentage(int points, SurveyScoreLevel expected)
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);
        var extra = points - 15;
        foreach (var row in definition.Rows)
        {
            var red = row.Traits.Single(trait => trait.Color == SurveyColor.Red);
            var others = row.Traits.Where(trait => trait.Color != SurveyColor.Red).ToList();
            var increase = Math.Min(extra, 2);
            others.Insert(3 - increase, red);
            extra -= increase;
            session.SetRanking(row.Id, others.Select(trait => trait.Id).ToArray());
            session.ConfirmRow(row.Id);
        }

        var score = session.CalculateResult().Scores.Single(score => score.Color == SurveyColor.Red);
        Assert.Equal(points, score.Points);
        Assert.Equal(points / 60d * 100, score.Percentage);
        Assert.Equal(expected, SurveyScoring.GetLevel(score.Percentage));
    }

    [Theory]
    [InlineData(33.999, SurveyScoreLevel.Low)]
    [InlineData(34, SurveyScoreLevel.Medium)]
    [InlineData(66, SurveyScoreLevel.Medium)]
    [InlineData(66.001, SurveyScoreLevel.High)]
    public void ScoreLevelUsesInclusiveMiddleBounds(double percentage, SurveyScoreLevel expected)
    {
        Assert.Equal(expected, SurveyScoring.GetLevel(percentage));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ScoreLevelRejectsInvalidPercentages(double percentage)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SurveyScoring.GetLevel(percentage));
    }

    [Fact]
    public void ScoringUsesFourToOneWeightsAndProducesExpectedBoundsAndPercentages()
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);

        foreach (var row in definition.Rows)
        {
            session.SetRanking(
                row.Id,
                row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
            session.ConfirmRow(row.Id);
        }

        var result = session.CalculateResult();
        var scores = result.Scores.ToDictionary(score => score.Color);

        Assert.Equal(60, scores[SurveyColor.Red].Points);
        Assert.Equal(45, scores[SurveyColor.Blue].Points);
        Assert.Equal(30, scores[SurveyColor.Yellow].Points);
        Assert.Equal(15, scores[SurveyColor.Green].Points);
        Assert.Equal(100d, scores[SurveyColor.Red].Percentage);
        Assert.Equal(75d, scores[SurveyColor.Blue].Percentage);
        Assert.Equal(50d, scores[SurveyColor.Yellow].Percentage);
        Assert.Equal(25d, scores[SurveyColor.Green].Percentage);
        Assert.All(result.Scores, score => Assert.InRange(score.Points, 15, 60));
        Assert.Equal(150, result.Scores.Sum(score => score.Points));
        Assert.Equal(SurveyColor.Red, result.DominantColor);
    }

    [Fact]
    public void ScoresAreSortedAndTopTieHasNoSingleDominantColor()
    {
        var definition = Load("pl");
        var answers = definition.Rows.Select((row, index) =>
        {
            var colors = index < 12
                ? Enumerable.Range(0, 4).Select(offset => (SurveyColor)(((4 - index % 4) + offset) % 4)).ToArray()
                : index == 12
                    ? [SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green]
                    : index == 13
                        ? [SurveyColor.Yellow, SurveyColor.Red, SurveyColor.Blue, SurveyColor.Green]
                        : [SurveyColor.Blue, SurveyColor.Green, SurveyColor.Red, SurveyColor.Yellow];
            var traitsByColor = row.Traits.ToDictionary(trait => trait.Color);
            return new SurveyRowAnswer(row.Id, colors.Select(color => traitsByColor[color].Id).ToArray(), true);
        });

        var result = SurveyScoring.Calculate(definition, answers);

        Assert.Equal(39, result.Scores[0].Points);
        Assert.Equal(39, result.Scores[1].Points);
        Assert.Equal(1, result.Scores[0].Rank);
        Assert.Equal(1, result.Scores[1].Rank);
        Assert.Equal(SurveyColor.Red, result.Scores[0].Color);
        Assert.Equal(SurveyColor.Blue, result.Scores[1].Color);
        Assert.Null(result.DominantColor);
        Assert.Equal(result.Scores.OrderByDescending(score => score.Points), result.Scores);
    }

    [Fact]
    public void ShufflingRowsAndTraitsDoesNotChangeTheCalculatedResult()
    {
        var definition = Load("pl");
        var expected = CalculateRedFirst(definition);
        var shuffled = SurveyRandomizer.Apply(definition, true, new Random(42));
        var withoutShuffle = SurveyRandomizer.Apply(definition, false, new Random(42));
        var actual = CalculateRedFirst(shuffled);

        Assert.NotEqual(definition.Rows.Select(row => row.Id), shuffled.Rows.Select(row => row.Id));
        Assert.Same(definition, withoutShuffle);
        Assert.Equal(expected.Scores, actual.Scores);
        Assert.Equal(expected.DominantColor, actual.DominantColor);
    }

    [Fact]
    public void ReportIsUnavailableUntilEveryRowIsConfirmedAndStateSurvivesNavigation()
    {
        var definition = Load("pl");
        var state = new SurveyFlowState();

        Assert.Null(state.Result);
        state.StartOrResume("pl", definition);
        var session = state.Session;

        for (var index = 0; index < definition.Rows.Count; index++)
        {
            var row = definition.Rows[index];
            session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
            if (index < definition.Rows.Count - 1)
            {
                session.ConfirmRow(row.Id);
            }
        }

        Assert.Null(state.Result);
        session.ConfirmRow(definition.Rows[^1].Id);
        Assert.NotNull(state.Result);

        state.StartOrResume("pl", Load("pl"));

        Assert.Same(session, state.Session);
        Assert.NotNull(state.Result);

        var firstRow = definition.Rows[0];
        state.Session.SetRanking(firstRow.Id, firstRow.Traits.Select(trait => trait.Id).Reverse().ToArray());

        Assert.False(state.Session.GetAnswer(firstRow.Id).IsConfirmed);
        Assert.Null(state.Result);

        state.Restart();

        Assert.Null(state.Result);
    }

    [Fact]
    public void StartingTheSurveyInAnotherCultureStartsAnUnconfirmedSession()
    {
        var state = new SurveyFlowState();
        var polish = Load("pl");

        state.StartOrResume("pl", polish);
        var firstPolishRow = polish.Rows[0];
        state.Session.SetRanking(firstPolishRow.Id, firstPolishRow.Traits.Select(trait => trait.Id).ToArray());
        state.Session.ConfirmRow(firstPolishRow.Id);

        state.StartOrResume("en", Load("en"));

        Assert.All(state.Definition.Rows, row => Assert.False(state.Session.GetAnswer(row.Id).IsConfirmed));
    }

    [Fact]
    public void DevelopmentShortcutIsUnavailableAndDoesNotConfirmRowsOutsideDevelopment()
    {
        var definition = Load("pl");
        var state = new SurveyFlowState();
        state.StartOrResume("pl", definition);
        var environment = new TestHostEnvironment("Production");
        var rankings = definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.False(SurveyDevelopmentActions.IsAvailable(environment));
        Assert.False(SurveyDevelopmentActions.ConfirmAllRows(environment, state.Session, rankings));
        Assert.All(definition.Rows, row => Assert.False(state.Session.GetAnswer(row.Id).IsConfirmed));
        Assert.Null(state.Result);
    }

    [Fact]
    public void DevelopmentShortcutConfirmsEveryRowThroughTheStandardSessionRules()
    {
        var definition = Load("pl");
        var state = new SurveyFlowState();
        state.StartOrResume("pl", definition);
        var environment = new TestHostEnvironment("Development");
        var rankings = definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.True(SurveyDevelopmentActions.IsAvailable(environment));
        Assert.True(SurveyDevelopmentActions.ConfirmAllRows(environment, state.Session, rankings));
        Assert.All(definition.Rows, row => Assert.True(state.Session.GetAnswer(row.Id).IsConfirmed));
        Assert.NotNull(state.Result);
    }

    [Fact]
    public void ReportLabelsAreLocalizedInPolishAndEnglish()
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);

        Assert.Equal("Zestaw cech {0}", resources.GetString("SurveyRowLabel", CultureInfo.GetCultureInfo("pl")));
        Assert.Equal("Trait set {0}", resources.GetString("SurveyRowLabel", CultureInfo.GetCultureInfo("en")));
        Assert.Equal("Potwierdź wszystkie zestawy", resources.GetString("SurveyCompleteAllTraits", CultureInfo.GetCultureInfo("pl")));
        Assert.Equal("Confirm all sets to view your report", resources.GetString("SurveyCompleteAllTraits", CultureInfo.GetCultureInfo("en")));
        Assert.Equal("Підтвердьте всі набори, щоб переглянути звіт", resources.GetString("SurveyCompleteAllTraits", CultureInfo.GetCultureInfo("uk")));
        Assert.Equal("Poznaj raport", resources.GetString("SurveyViewReport", CultureInfo.GetCultureInfo("pl")));
        Assert.Equal("Explore report", resources.GetString("SurveyViewReport", CultureInfo.GetCultureInfo("en")));
        Assert.Equal("Potwierdź wszystkie zestawy (tylko wersja deweloperska)",
            resources.GetString("SurveyConfirmAllRowsDevelopment", CultureInfo.GetCultureInfo("pl")));
        Assert.Equal("Confirm all sets (development only)",
            resources.GetString("SurveyConfirmAllRowsDevelopment", CultureInfo.GetCultureInfo("en")));
    }

    [Fact]
    public void UnknownCulturesAreNotSilentlyMappedToAnotherTranslation()
    {
        Assert.Throws<NotSupportedException>(() =>
            SurveyDataLoader.GetDataFilePath("SurveyData", "fr-FR"));
    }

    [Fact]
    public void UkrainianRegionalCultureUsesUkrainianSurveyData()
    {
        var path = SurveyDataLoader.GetDataFilePath(Path.Combine(AppContext.BaseDirectory, "SurveyData"), "uk-UA");
        var definition = SurveyDataLoader.Load(path);

        Assert.Equal("uk", definition.Language);
        Assert.Equal(15, definition.Rows.Count);
    }

    [Fact]
    public void HomeAndColorSurveyAreAnonymousWhileIdentityManagementRemainsProtected()
    {
        Assert.NotNull(typeof(MindColors.Components.Pages.Index).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(MindColors.Features.MindColors.Survey).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(MindColors.Features.MindColors.SurveyReport).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(MindColors.Components.Pages.ApplicationUsers).GetCustomAttributes(typeof(AuthorizeAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(MindColors.Components.Pages.ApplicationRoles).GetCustomAttributes(typeof(AuthorizeAttribute), true).SingleOrDefault());
    }

    private static SurveyDefinition Load(string language)
    {
        return SurveyDataLoader.Load(Path.Combine(
            AppContext.BaseDirectory,
            "SurveyData",
            $"survey.{language}.json"));
    }

    private static SurveyResult CalculateRedFirst(SurveyDefinition definition)
    {
        var colorOrder = new[] { SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green };
        var answers = definition.Rows.Select(row =>
        {
            var traitsByColor = row.Traits.ToDictionary(trait => trait.Color);
            return new SurveyRowAnswer(
                row.Id,
                colorOrder.Select(color => traitsByColor[color].Id).ToArray(),
                true);
        });
        return SurveyScoring.Calculate(definition, answers);
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ebadanie.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
