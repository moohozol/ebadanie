using MindColors.Features.MindColors;
using System.Text.RegularExpressions;
using System.Text.Json;
using Xunit;

namespace MindColors.Tests;

public sealed class SurveyRecommendationTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void EveryTraitHasBothDescriptionsInEachLanguage(string language)
    {
        var definition = Load(language);
        var descriptions = SurveyRecommendations.LoadDescriptions(DataDirectory, definition);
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
        var definition = Load("pl");
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", definition);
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

        var descriptions = SurveyRecommendations.LoadDescriptions(DataDirectory, definition);
        var recommendations = SurveyRecommendations.Create(flow, descriptions);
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
            Assert.Equal(expectedTraits.Select(trait => trait.Text), recommendation.Traits.Select(trait => trait.Text));
            Assert.Equal(expectedTraits.Select(trait => descriptions[trait.Id][recommendation.Weight.ToString()]),
                recommendation.Traits.Select(trait => trait.Description));
        }
    }

    [Fact]
    public void IncompleteSurveyCannotGenerateRecommendations()
    {
        var definition = Load("pl");
        var flow = new SurveyFlowState();
        flow.StartOrResume("pl", definition);
        var descriptions = SurveyRecommendations.LoadDescriptions(DataDirectory, definition);
        Assert.Throws<InvalidOperationException>(() => SurveyRecommendations.Create(flow, descriptions));
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public void ReportSnapshotRoundTripsAnswersScoresAndRecommendations(string language)
    {
        var definition = Load(language);
        var flow = new SurveyFlowState();
        flow.StartOrResume(language, definition);
        foreach (var row in definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        var descriptions = SurveyRecommendations.LoadDescriptions(DataDirectory, definition);
        var snapshot = SurveyReportSnapshot.Create(flow, descriptions);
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

    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data");
    private static SurveyDefinition Load(string language) =>
        SurveyDataLoader.Load(Path.Combine(AppContext.BaseDirectory, "SurveyData", $"survey.{language}.json"));
}
