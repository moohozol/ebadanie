using Ebadanie.Features.MindColors;
using System.Text.RegularExpressions;
using System.Text.Json;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyRecommendationTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void EveryTraitHasBothDescriptionsInEachLanguage(string language)
    {
        var content = Load(language);
        var descriptions = content.RecommendationDescriptions;
        Assert.Equal(60, descriptions.Count);
        Assert.All(descriptions.Values, value =>
        {
            foreach (var weight in new[] { "3", "4" })
            {
                var text = value[weight];
                Assert.False(string.IsNullOrWhiteSpace(text));
                Assert.InRange(Regex.Matches(text, @"[.!?](?=\s|$)").Count, 3, 5);
            }
        });
        if (language == "pl")
        {
            Assert.Contains("lubisz konkurować.", descriptions["competing"]["4"]);
            Assert.Contains("zwykle konkurujesz z innymi.", descriptions["competing"]["3"]);
        }
    }

    [Theory]
    [InlineData("high", 2)]
    [InlineData("single", 1)]
    [InlineData("tie", 2)]
    [InlineData("fallback", 1)]
    public void SelectsQualifyingColorsAndOnlyTheAppropriateWeight(string scenario, int expectedCount)
    {
        var content = Load("pl");
        var definition = content.Definition;
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", content);
        for (var index = 0; index < definition.Rows.Count; index++)
        {
            var row = definition.Rows[index];
            SurveyColor[] colors;
            if (scenario == "high")
                colors = index < 8 ? [SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green]
                    : [SurveyColor.Blue, SurveyColor.Red, SurveyColor.Yellow, SurveyColor.Green];
            else if (scenario == "fallback")
            {
                var other = new[] { SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green };
                colors = [other[index % 3], SurveyColor.Red, other[(index + 1) % 3], other[(index + 2) % 3]];
            }
            else if (index < 12)
                colors = Enumerable.Range(0, 4).Select(offset => (SurveyColor)(((4 - index % 4) + offset) % 4)).ToArray();
            else if (index == 12)
                colors = [SurveyColor.Red, SurveyColor.Blue, SurveyColor.Yellow, SurveyColor.Green];
            else if (index == 13)
                colors = scenario == "single" ? [SurveyColor.Yellow, SurveyColor.Green, SurveyColor.Blue, SurveyColor.Red]
                    : [SurveyColor.Yellow, SurveyColor.Red, SurveyColor.Blue, SurveyColor.Green];
            else
                colors = [SurveyColor.Blue, SurveyColor.Green, SurveyColor.Red, SurveyColor.Yellow];

            var traits = row.Traits.ToDictionary(trait => trait.Color);
            flow.Session.SetRanking(row.Id, colors.Select(color => traits[color].Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var selections = SurveyRecommendationSelector.Select(flow);
        var recommendations = SurveyRecommendations.Localize(selections, definition, content);
        Assert.Equal(scenario is "high" or "fallback",
            flow.Result!.Scores.Any(score => SurveyScoring.GetLevel(score.Percentage) == SurveyScoreLevel.High));
        Assert.Equal(expectedCount, recommendations.Count);
        Assert.Equal(scenario is "high" or "tie" ? [SurveyColor.Red, SurveyColor.Blue]
                : scenario == "single" ? [SurveyColor.Blue] : [SurveyColor.Red],
            recommendations.Select(item => item.Color));
        foreach (var recommendation in recommendations)
        {
            Assert.Equal(scenario == "fallback" ? 3 : 4, recommendation.Weight);
            var expectedTraits = definition.Rows.Select(row =>
            {
                var answer = flow.Session.GetAnswer(row.Id);
                var id = answer.RankedTraitIds[4 - recommendation.Weight];
                return row.Traits.Single(trait => trait.Id == id);
            }).Where(trait => trait.Color == recommendation.Color).ToArray();
            Assert.Equal(expectedTraits.Select(trait => content.TraitTexts[trait.Id]),
                recommendation.Traits.Select(trait => trait.Text));
            Assert.Equal(expectedTraits.Select(trait =>
                    content.RecommendationDescriptions[trait.Id][recommendation.Weight.ToString()]),
                recommendation.Traits.Select(trait => trait.Description));
        }
    }

    [Fact]
    public void IncompleteSurveyCannotGenerateRecommendations()
    {
        var content = Load("pl");
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", content);
        Assert.Throws<InvalidOperationException>(() => SurveyRecommendationSelector.Select(flow));
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void ReportSnapshotRoundTripsAnswersScoresAndRecommendations(string language)
    {
        var content = Load(language);
        var definition = content.Definition;
        var flow = new SurveyFlowState();
        flow.StartOrResume(language, content);
        foreach (var row in definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var snapshot = SurveyReportSnapshot.Create(flow);
        var restored = JsonSerializer.Deserialize<SurveyReportSnapshot>(JsonSerializer.Serialize(snapshot))!;
        flow.Restart();

        Assert.Equal(language, restored.Language);
        Assert.Equal(definition.Rows.Count, restored.Answers.Count);
        Assert.All(restored.Answers, answer => Assert.True(answer.IsConfirmed));
        Assert.Equal(snapshot.Answers.SelectMany(answer => answer.RankedTraitIds),
            restored.Answers.SelectMany(answer => answer.RankedTraitIds));
        Assert.Equal(snapshot.Result.Scores, restored.Result.Scores);
        Assert.Equal(snapshot.Result.DominantColor, restored.Result.DominantColor);
        Assert.Equal(snapshot.Levels, restored.Levels);
        Assert.Equal(snapshot.Recommendations.SelectMany(item => item.Traits),
            restored.Recommendations.SelectMany(item => item.Traits));
    }

    [Fact]
    public void RecommendationSelectionUsesStableIdsAndLocalizesDescriptionsSeparately()
    {
        var polish = SelectRecommendations(Load("pl"));
        var english = SelectRecommendations(Load("en"));

        Assert.Equal(polish.Selections.Select(selection => selection.Color), english.Selections.Select(selection => selection.Color));
        Assert.Equal(polish.Selections.Select(selection => selection.Weight), english.Selections.Select(selection => selection.Weight));
        Assert.Equal(polish.Selections.SelectMany(selection => selection.TraitIds),
            english.Selections.SelectMany(selection => selection.TraitIds));
        var polishDescriptions = polish.Recommendations
            .SelectMany(recommendation => recommendation.Traits).Select(trait => trait.Description).ToArray();
        var englishDescriptions = english.Recommendations
            .SelectMany(recommendation => recommendation.Traits).Select(trait => trait.Description).ToArray();
        Assert.Equal(polishDescriptions.Length, englishDescriptions.Length);
        Assert.NotEqual(polishDescriptions[0], englishDescriptions[0]);
    }

    private static (IReadOnlyList<SurveyRecommendationSelection> Selections, IReadOnlyList<SurveyRecommendation> Recommendations)
        SelectRecommendations(MindColorsPageContent content)
    {
        var flow = new SurveyFlowState();
        flow.StartOrResume(content.Language, content);
        foreach (var row in content.Definition.Rows)
        {
            var traitsByColor = row.Traits.ToDictionary(trait => trait.Color);
            flow.Session.SetRanking(row.Id, Enum.GetValues<SurveyColor>()
                .Select(color => traitsByColor[color].Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var selections = SurveyRecommendationSelector.Select(flow);
        return (selections, SurveyRecommendations.Localize(selections, content.Definition, content));
    }

    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data");
    private static MindColorsPageContent Load(string language) =>
        SurveyDataLoader.Load(Path.Combine(DataDirectory, $"mindcolors.{language}.json"));
}
