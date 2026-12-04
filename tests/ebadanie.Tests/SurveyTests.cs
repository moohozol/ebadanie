using System.Globalization;
using System.Resources;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyTests
{
    private static readonly DateTimeOffset TestNow = DateTimeOffset.FromUnixTimeSeconds(2_000_000_000);
    private static readonly IConfiguration AuthConfiguration = new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["AzureAd:TenantId"] = "11111111-1111-1111-1111-111111111111",
            ["AzureAd:ClientId"] = "22222222-2222-2222-2222-222222222222",
            ["AzureAd:ClientSecret"] = "test-secret"
        }).Build();

    private static ClaimsPrincipal Member(long expires) => new(new ClaimsIdentity(
        [new Claim("tid", "11111111-1111-1111-1111-111111111111"), new Claim("acct", "0"),
         new Claim("urn:ebadanie:session-expires", expires.ToString(CultureInfo.InvariantCulture))], "test"));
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
        var content = LoadPage("pl");
        var definition = content.Definition;

        Assert.Equal(15, definition.Rows.Count);
        Assert.Equal(ExpectedPolishRows.Length, definition.Rows.Count);
        for (var rowIndex = 0; rowIndex < ExpectedPolishRows.Length; rowIndex++)
        {
            Assert.Equal(ExpectedPolishRows[rowIndex],
                definition.Rows[rowIndex].Traits.Select(trait => content.TraitTexts[trait.Id]));
            Assert.Equal(
                new[] { SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green },
                definition.Rows[rowIndex].Traits.Select(trait => trait.Color));
        }
    }

    [Fact]
    public void TranslationsUseTheSameStableTraitIdsAndColors()
    {
        var polish = LoadPage("pl");
        foreach (var language in new[] { "en", "uk" })
        {
            var translation = LoadPage(language);
            Assert.Equal(language, translation.Language);
            Assert.Equal(polish.Definition.Rows.Select(row => row.Id), translation.Definition.Rows.Select(row => row.Id));
            for (var rowIndex = 0; rowIndex < polish.Definition.Rows.Count; rowIndex++)
            {
                Assert.Equal(
                    polish.Definition.Rows[rowIndex].Traits.Select(trait => (trait.Id, trait.Color)),
                    translation.Definition.Rows[rowIndex].Traits.Select(trait => (trait.Id, trait.Color)));
                Assert.All(translation.Definition.Rows[rowIndex].Traits,
                    trait => Assert.False(string.IsNullOrWhiteSpace(translation.TraitTexts[trait.Id])));
            }
        }
    }

    [Fact]
    public void AlphabetizerUsesEachTranslationAndPreservesTraitAssignments()
    {
        foreach (var language in new[] { "pl", "en", "uk" })
        {
            var content = LoadPage(language);
            var definition = content.Definition;
            var originalTraitIds = definition.Rows.Select(row => row.Traits.Select(trait => trait.Id).ToArray()).ToArray();
            var sorted = SurveyAlphabetizer.Apply(definition, content.TraitTexts, language);
            var comparer = StringComparer.Create(CultureInfo.GetCultureInfo(language), ignoreCase: true);

            Assert.Equal(definition.Rows.Select(row => row.Id), sorted.Rows.Select(row => row.Id));
            for (var rowIndex = 0; rowIndex < definition.Rows.Count; rowIndex++)
            {
                var originalRow = definition.Rows[rowIndex];
                var sortedRow = sorted.Rows[rowIndex];
                Assert.Equal(
                    originalRow.Traits
                        .OrderBy(trait => content.TraitTexts[trait.Id], comparer)
                        .ThenBy(trait => trait.Id, StringComparer.Ordinal)
                        .Select(trait => (trait.Id, trait.Color, content.TraitTexts[trait.Id])),
                    sortedRow.Traits.Select(trait => (trait.Id, trait.Color, content.TraitTexts[trait.Id])));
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
            var content = LoadPage(language);
            foreach (var trait in content.Definition.Rows.SelectMany(row => row.Traits))
            {
                var words = content.TraitTexts[trait.Id]
                    .ToLowerInvariant()
                    .Split([' ', '-', ',', '.', '\'', '’'], StringSplitOptions.RemoveEmptyEntries);
                Assert.DoesNotContain(words, word => colorNames.Contains(word, StringComparer.Ordinal));
            }
        }
    }

    [Fact]
    public void SurveySeedKeepsShufflingDisabledByDefault()
    {
        Assert.False(LoadPage("pl").ShuffleOrder);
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

    [Theory]
    [InlineData(SurveyColor.Red)]
    [InlineData(SurveyColor.Blue)]
    [InlineData(SurveyColor.Yellow)]
    [InlineData(SurveyColor.Green)]
    public void ExampleReportsGiveTheSelectedColorFourAndRandomizeOtherRanks(SurveyColor featuredColor)
    {
        var content = LoadPage("en");
        var existingFlow = new SurveyFlowState();
        existingFlow.StartOrResume("en", content);
        var partialRow = content.Definition.Rows[0];
        var partialRanking = partialRow.Traits.Reverse().Select(trait => trait.Id).ToArray();
        existingFlow.Session.SetRanking(partialRow.Id, partialRanking);

        var example = SurveyExampleReport.CreateFlow(content, featuredColor, new Random(42));

        Assert.NotSame(existingFlow, example);
        Assert.Null(existingFlow.Result);
        Assert.Equal(partialRanking, existingFlow.Session.GetAnswer(partialRow.Id).RankedTraitIds);
        Assert.False(existingFlow.Session.GetAnswer(partialRow.Id).IsConfirmed);
        Assert.Equal(60, example.Result!.Scores.Single(score => score.Color == featuredColor).Points);
        Assert.All(example.Result.Scores.Where(score => score.Color != featuredColor),
            score => Assert.InRange(score.Points, 15, 45));

        var rankOrders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in content.Definition.Rows)
        {
            var answer = example.Session.GetAnswer(row.Id);
            Assert.True(answer.IsConfirmed);
            Assert.True(SurveyAnswerRules.IsValidRanking(row, answer.RankedTraitIds));
            var rankedColors = answer.RankedTraitIds.Select(id => row.Traits.Single(trait => trait.Id == id).Color).ToArray();
            Assert.Equal(featuredColor, rankedColors[0]);
            Assert.Equal(Enum.GetValues<SurveyColor>().Order(), rankedColors.Order());
            var rankPoints = answer.RankedTraitIds
                .Select((_, index) => SurveyAnswerRules.GetPointsForRank(index))
                .ToArray();
            Assert.Equal(4, rankPoints[0]);
            Assert.Equal(new[] { 1, 2, 3 }, rankPoints.Skip(1).Order());
            rankOrders.Add(string.Join(",", rankedColors.Skip(1)));
        }

        Assert.True(rankOrders.Count > 1);
        var recommendations = SurveyRecommendationSelector.Select(example);
        Assert.Equal(4, recommendations.Single(selection => selection.Color == featuredColor).Weight);
        Assert.All(recommendations.Where(selection => selection.Color != featuredColor),
            selection => Assert.Equal(3, selection.Weight));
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

    [Fact]
    public void StoredRankingsAreCopiedAndReadOnly()
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);
        var row = definition.Rows[0];
        var ranking = row.Traits.Select(trait => trait.Id).ToList();
        var originalFirstId = ranking[0];

        session.SetRanking(row.Id, ranking);
        ranking[0] = ranking[1];

        var stored = session.GetAnswer(row.Id).RankedTraitIds;
        Assert.Equal(originalFirstId, stored[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)stored).Add("unexpected"));
    }

    [Theory]
    [InlineData(0, 3, new[] { 1, 2, 3, 0 })]
    [InlineData(3, 0, new[] { 3, 0, 1, 2 })]
    [InlineData(1, 3, new[] { 0, 2, 3, 1 })]
    [InlineData(2, 0, new[] { 2, 0, 1, 3 })]
    public void ReorderingToEitherEdgePreservesSavedRankingAndPoints(int source, int target, int[] expected)
    {
        var definition = Load("pl");
        var session = new SurveySession(definition);
        var firstRow = definition.Rows[0];
        var original = firstRow.Traits.Select(trait => trait.Id).ToArray();
        var ranking = original.ToList();

        Survey.MoveToIndex(ranking, source, target);
        Assert.Equal(expected.Select(index => original[index]), ranking);

        foreach (var row in definition.Rows)
        {
            session.SetRanking(row.Id, row == firstRow ? ranking : row.Traits.Select(trait => trait.Id).ToArray());
            session.ConfirmRow(row.Id);
        }

        Assert.Equal(ranking, session.GetAnswer(firstRow.Id).RankedTraitIds);
        var result = session.CalculateResult();
        foreach (var trait in firstRow.Traits)
        {
            var otherRowsPoints = definition.Rows.Skip(1).Sum(row =>
                SurveyAnswerRules.GetPointsForRank(row.Traits.ToList().FindIndex(item => item.Color == trait.Color)));
            Assert.Equal(otherRowsPoints + SurveyAnswerRules.GetPointsForRank(ranking.IndexOf(trait.Id)),
                result.Scores.Single(score => score.Color == trait.Color).Points);
        }
    }

    [Fact]
    public void ScoringRejectsMalformedAnswersThatBypassTheSession()
    {
        var definition = Load("pl");
        var validAnswers = definition.Rows.Select(row =>
            new SurveyRowAnswer(row.Id, row.Traits.Select(trait => trait.Id).ToArray(), true)).ToArray();
        var first = validAnswers[0];
        validAnswers[0] = first with
        {
            RankedTraitIds = [first.RankedTraitIds[0], first.RankedTraitIds[0], first.RankedTraitIds[2], first.RankedTraitIds[3]]
        };

        Assert.Throws<InvalidOperationException>(() => SurveyScoring.Calculate(definition, validAnswers));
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
        var content = LoadPage("pl");
        var definition = content.Definition;
        var state = new SurveyFlowState();

        Assert.Null(state.Result);
        state.StartOrResume("pl", content);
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

        state.StartOrResume("pl", LoadPage("pl"));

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
        var polish = LoadPage("pl");

        state.StartOrResume("pl", polish);
        var firstPolishRow = polish.Definition.Rows[0];
        state.Session.SetRanking(firstPolishRow.Id, firstPolishRow.Traits.Select(trait => trait.Id).ToArray());
        state.Session.ConfirmRow(firstPolishRow.Id);

        state.StartOrResume("en", LoadPage("en"));

        Assert.All(state.Definition.Rows, row => Assert.False(state.Session.GetAnswer(row.Id).IsConfirmed));
    }

    [Fact]
    public void DevelopmentShortcutIsUnavailableAndDoesNotConfirmRowsOutsideDevelopment()
    {
        var content = LoadPage("pl");
        var definition = content.Definition;
        var state = new SurveyFlowState();
        state.StartOrResume("pl", content);
        var environment = new TestHostEnvironment("Production");
        var rankings = definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.False(SurveyDevelopmentActions.IsAvailable(environment, null, AuthConfiguration, TestNow));
        Assert.False(SurveyDevelopmentActions.ConfirmAllRows(environment, null, AuthConfiguration, TestNow, state.Session, rankings));
        Assert.All(definition.Rows, row => Assert.False(state.Session.GetAnswer(row.Id).IsConfirmed));
        Assert.Null(state.Result);
    }

    [Fact]
    public void DevelopmentShortcutConfirmsEveryRowThroughTheStandardSessionRules()
    {
        var content = LoadPage("pl");
        var definition = content.Definition;
        var state = new SurveyFlowState();
        state.StartOrResume("pl", content);
        var environment = new TestHostEnvironment("Development");
        var rankings = definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.True(SurveyDevelopmentActions.IsAvailable(environment, null, AuthConfiguration, TestNow));
        Assert.True(SurveyDevelopmentActions.ConfirmAllRows(environment, null, AuthConfiguration, TestNow, state.Session, rankings));
        Assert.All(definition.Rows, row => Assert.True(state.Session.GetAnswer(row.Id).IsConfirmed));
        Assert.NotNull(state.Result);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Test")]
    public void RandomAnswersAreUnavailableOutsideDevelopment(string environmentName)
    {
        var state = new SurveyFlowState();
        state.StartOrResume("pl", LoadPage("pl"));
        var firstRow = state.Definition.Rows[0];
        var ranking = firstRow.Traits.Select(trait => trait.Id).ToArray();
        state.Session.SetRanking(firstRow.Id, ranking);
        state.Session.ConfirmRow(firstRow.Id);

        Assert.False(SurveyDevelopmentActions.GenerateRandomAnswers(
            new TestHostEnvironment(environmentName), null, AuthConfiguration, TestNow, state, new Random(42)));
        Assert.Equal(ranking, state.Session.GetAnswer(firstRow.Id).RankedTraitIds);
        Assert.True(state.Session.GetAnswer(firstRow.Id).IsConfirmed);
        Assert.Null(state.Result);
    }

    [Fact]
    public void RandomAnswersConfirmValidRankingsAndReplacePreviouslySavedState()
    {
        var state = new SurveyFlowState();
        state.StartOrResume("pl", LoadPage("pl"));
        var environment = new TestHostEnvironment("Development");

        Assert.True(SurveyDevelopmentActions.GenerateRandomAnswers(environment, null, AuthConfiguration, TestNow, state, new Random(42)));
        Assert.NotNull(state.Result);
        var firstRankings = state.Definition.Rows.ToDictionary(
            row => row.Id, row => state.Session.GetAnswer(row.Id).RankedTraitIds.ToArray());
        state.SetSavedReport(SurveyReportSnapshot.Create(state), "old-access-code");

        Assert.True(SurveyDevelopmentActions.GenerateRandomAnswers(environment, null, AuthConfiguration, TestNow, state, new Random(42)));
        Assert.NotNull(state.Result);
        Assert.Null(state.SavedReport);
        Assert.Null(state.ReportAccessCode);
        Assert.Contains(state.Definition.Rows, row =>
            !firstRankings[row.Id].SequenceEqual(state.Session.GetAnswer(row.Id).RankedTraitIds));
        Assert.All(state.Definition.Rows, row =>
        {
            var answer = state.Session.GetAnswer(row.Id);
            Assert.True(answer.IsConfirmed);
            Assert.True(SurveyAnswerRules.IsValidRanking(row, answer.RankedTraitIds));
        });
    }

    [Fact]
    public void AuthenticatedMemberCanUseBothShortcutsOutsideDevelopmentWithoutARole()
    {
        var state = new SurveyFlowState();
        state.StartOrResume("pl", LoadPage("pl"));
        var env = new TestHostEnvironment("Production");
        var member = Member(TestNow.ToUnixTimeSeconds() + 1);
        var rankings = state.Definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.True(SurveyDevelopmentActions.IsAvailable(env, member, AuthConfiguration, TestNow));
        Assert.True(SurveyDevelopmentActions.ConfirmAllRows(env, member, AuthConfiguration, TestNow, state.Session, rankings));
        Assert.NotNull(state.Result);
        Assert.True(SurveyDevelopmentActions.GenerateRandomAnswers(env, member, AuthConfiguration, TestNow, state, new Random(42)));
        Assert.All(state.Definition.Rows, row =>
            Assert.True(SurveyAnswerRules.IsValidRanking(row, state.Session.GetAnswer(row.Id).RankedTraitIds)));
    }

    [Fact]
    public void ExpiredSessionCannotUseShortcutsOrAlterSurvey()
    {
        var state = new SurveyFlowState();
        state.StartOrResume("pl", LoadPage("pl"));
        var env = new TestHostEnvironment("Production");
        var member = Member(TestNow.ToUnixTimeSeconds() + 1);
        var rankings = state.Definition.Rows.Select(row =>
            (row.Id, (IReadOnlyList<string>)row.Traits.Select(trait => trait.Id).ToArray()));

        Assert.True(SurveyDevelopmentActions.IsAvailable(env, member, AuthConfiguration, TestNow));
        var expiredAt = TestNow.AddSeconds(1);
        Assert.False(SurveyDevelopmentActions.ConfirmAllRows(env, member, AuthConfiguration, expiredAt, state.Session, rankings));
        Assert.False(SurveyDevelopmentActions.GenerateRandomAnswers(env, member, AuthConfiguration, expiredAt, state, new Random(42)));
        Assert.All(state.Definition.Rows, row => Assert.False(state.Session.GetAnswer(row.Id).IsConfirmed));
        Assert.Null(state.Result);
    }

    [Fact]
    public void ReportLabelsAreLocalizedInPolishAndEnglish()
    {
        var polish = LoadPage("pl").PageTexts;
        var english = LoadPage("en").PageTexts;
        var ukrainian = LoadPage("uk").PageTexts;

        Assert.Equal("Zestaw cech {0}", polish["SurveyRowLabel"]);
        Assert.Equal("Trait set {0}", english["SurveyRowLabel"]);
        Assert.Equal("Potwierdź wszystkie zestawy", polish["SurveyCompleteAllTraits"]);
        Assert.Equal("Confirm all sets to view your report", english["SurveyCompleteAllTraits"]);
        Assert.Equal("Підтвердьте всі набори, щоб переглянути звіт", ukrainian["SurveyCompleteAllTraits"]);
        Assert.Equal("Poznaj raport", polish["SurveyViewReport"]);
        Assert.Equal("Explore report", english["SurveyViewReport"]);
        Assert.Equal("Potwierdź wszystkie zestawy",
            polish["SurveyConfirmAllRowsDevelopment"]);
        Assert.Equal("Confirm all sets",
            english["SurveyConfirmAllRowsDevelopment"]);
        Assert.Equal("Підтвердити всі набори",
            ukrainian["SurveyConfirmAllRowsDevelopment"]);
        Assert.Equal("Wygeneruj dane losowe", polish["SurveyGenerateRandomDevelopment"]);
        Assert.Equal("Generate random data", english["SurveyGenerateRandomDevelopment"]);
        Assert.Equal("Згенерувати випадкові дані", ukrainian["SurveyGenerateRandomDevelopment"]);
    }

    [Fact]
    public void NewLanguageCulturesUseAnExtensiblePageJsonFileName()
    {
        Assert.Equal(Path.Combine("Features", "MindColors", "Data", "mindcolors.fr.json"),
            SurveyDataLoader.GetDataFilePath(Path.Combine("Features", "MindColors", "Data"), "fr-FR"));
    }

    [Fact]
    public void UkrainianRegionalCultureUsesUkrainianPageJson()
    {
        var path = SurveyDataLoader.GetDataFilePath(
            Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data"), "uk-UA");
        var content = SurveyDataLoader.Load(path);

        Assert.Equal("uk", content.Language);
        Assert.Equal(15, content.Definition.Rows.Count);
    }

    [Fact]
    public void HomeAndColorSurveyAreAnonymousWhileLocalIdentityManagementIsNotRoutable()
    {
        Assert.NotNull(typeof(Ebadanie.Components.Pages.Index).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(Ebadanie.Features.MindColors.Survey).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.NotNull(typeof(Ebadanie.Features.MindColors.SurveyReport).GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());
        Assert.Empty(typeof(Ebadanie.Components.Pages.ApplicationUsers).GetCustomAttributes(typeof(Microsoft.AspNetCore.Components.RouteAttribute), true));
        Assert.Empty(typeof(Ebadanie.Components.Pages.ApplicationRoles).GetCustomAttributes(typeof(Microsoft.AspNetCore.Components.RouteAttribute), true));
        Assert.True(Attribute.IsDefined(typeof(Ebadanie.Features.Identity.Users.ApplicationUsersController), typeof(Microsoft.AspNetCore.Mvc.NonControllerAttribute)));
        Assert.True(Attribute.IsDefined(typeof(Ebadanie.Features.Identity.Roles.ApplicationRolesController), typeof(Microsoft.AspNetCore.Mvc.NonControllerAttribute)));
    }

    private static MindColorsPageContent LoadPage(string language)
    {
        return SurveyDataLoader.Load(Path.Combine(
            AppContext.BaseDirectory,
            "Features",
            "MindColors",
            "Data",
            $"mindcolors.{language}.json"));
    }

    private static SurveyDefinition Load(string language) => LoadPage(language).Definition;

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
