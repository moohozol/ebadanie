using System.Globalization;
using System.Resources;
using System.Text.Json;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

internal static class MindColorsTestContent
{
    public static SurveyDefinitionProvider Provider { get; } = new(
        Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data"));
}

public sealed class SurveyContentTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task PageJsonContainsLocalizedPageAndDomainContent(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        var definition = await MindColorsTestContent.Provider.LoadAsync(language);
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);

        Assert.Equal(15, definition.Rows.Count);
        Assert.Equal(60, definition.Rows.Sum(row => row.Traits.Count));
        Assert.Equal(Enum.GetValues<SurveyColor>().Length, definition.ColorNames.Count);
        Assert.Equal(Enum.GetValues<SurveyColor>().Length, definition.ColorIntroductionStories.Count);
        Assert.Equal(60, definition.RecommendationDescriptions.Count);
        Assert.Equal(64, definition.PageTexts.Count);
        Assert.All(definition.PageTexts.Keys, key => Assert.Null(resources.GetString(key, culture)));
        Assert.Null(resources.GetString("ColorRed", culture));
        Assert.Null(resources.GetString("ColorIntroductionBookTitle", culture));
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task JsonContentPreservesSurveyResultsAndSavedReport(string language)
    {
        var definition = await MindColorsTestContent.Provider.LoadAsync(language);
        Assert.All(definition.RecommendationDescriptions.Values, weights =>
        {
            Assert.False(string.IsNullOrWhiteSpace(weights["3"]));
            Assert.False(string.IsNullOrWhiteSpace(weights["4"]));
        });

        var flow = CompleteSurvey(definition);
        var recommendations = SurveyRecommendations.Create(flow, definition.RecommendationDescriptions);
        var snapshot = SurveyReportSnapshot.Create(flow, definition.RecommendationDescriptions);
        var restored = JsonSerializer.Deserialize<SurveyReportSnapshot>(JsonSerializer.Serialize(snapshot))!;

        Assert.Equal(4, flow.Result!.Scores.Count);
        Assert.Equal(recommendations.SelectMany(item => item.Traits), snapshot.Recommendations.SelectMany(item => item.Traits));
        Assert.Equal(snapshot.ColorNames, restored.ColorNames);
        Assert.Equal(snapshot.Result.Scores, restored.Result.Scores);
        Assert.Equal(snapshot.Recommendations.SelectMany(item => item.Traits),
            restored.Recommendations.SelectMany(item => item.Traits));
    }

    [Fact]
    public async Task ConcurrentSessionsShareOneImmutableDefinitionPerLanguage()
    {
        var loads = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(_ => MindColorsTestContent.Provider.LoadAsync("en-US")));
        var ukrainian = await MindColorsTestContent.Provider.LoadAsync("uk-UA");

        Assert.All(loads, definition => Assert.Same(loads[0], definition));
        Assert.NotSame(loads[0], ukrainian);
        Assert.NotEqual(loads[0].PageTexts["SurveyTitle"], ukrainian.PageTexts["SurveyTitle"]);
    }

    [Fact]
    public async Task CachedDefinitionCollectionsCannotBeMutated()
    {
        var definition = await MindColorsTestContent.Provider.LoadAsync("en");
        var row = definition.Rows[0];
        var weights = definition.RecommendationDescriptions.First().Value;

        Assert.Throws<NotSupportedException>(() => ((IList<SurveyRow>)definition.Rows).Add(row));
        Assert.Throws<NotSupportedException>(() => ((IList<SurveyTrait>)row.Traits).Add(row.Traits[0]));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)definition.PageTexts).Add("extra", "text"));
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary<string, IReadOnlyDictionary<string, string>>)definition.RecommendationDescriptions)
                .Add("extra", weights));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)weights).Add("5", "text"));
    }

    [Fact]
    public async Task JsonLocalizerFormatsPageTextAndRejectsMissingTranslations()
    {
        var definition = await MindColorsTestContent.Provider.LoadAsync("pl");
        var localizer = new SurveyJsonLocalizer(definition.PageTexts, CultureInfo.GetCultureInfo("pl"));

        Assert.Equal("Zestaw cech 4", localizer["SurveyRowLabel", 4].Value);
        Assert.Throws<InvalidDataException>(() => localizer["MissingMindColorsText"]);
    }

    [Fact]
    public async Task MissingPageFileFailsExplicitly()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var provider = new SurveyDefinitionProvider(directory);

        try
        {
            await Assert.ThrowsAsync<FileNotFoundException>(() => provider.LoadAsync("fr-FR"));
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    [Fact]
    public async Task InvalidPageJsonFailsExplicitly()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"ebadanie-mindcolors-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "mindcolors.en.json"), "{ invalid");
            var provider = new SurveyDefinitionProvider(directory);

            await Assert.ThrowsAsync<JsonException>(() => provider.LoadAsync("en"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SurveyFlowState CompleteSurvey(SurveyDefinition definition)
    {
        var flow = new SurveyFlowState();
        flow.StartOrResume(definition.Language, definition);
        foreach (var row in definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        return flow;
    }
}
