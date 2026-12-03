using System.Globalization;
using System.Resources;
using System.Text.Json;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

internal static class MindColorsTestContent
{
    public static MindColorsPageContentProvider Provider { get; } = new(
        Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data"));
}

public sealed class SurveyContentTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task PageJsonSeparatesDomainDefinitionFromLocalizedContent(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        var content = await MindColorsTestContent.Provider.LoadAsync(language);
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Features", "MindColors", "Data", $"mindcolors.{language}.json")));

        Assert.False(document.RootElement.TryGetProperty("rows", out _));
        Assert.True(document.RootElement.TryGetProperty("definition", out _));
        Assert.True(document.RootElement.TryGetProperty("content", out _));
        Assert.Equal(15, content.Definition.Rows.Count);
        Assert.Equal(60, content.Definition.Rows.Sum(row => row.Traits.Count));
        Assert.Equal(60, content.TraitTexts.Count);
        Assert.Equal(Enum.GetValues<SurveyColor>().Length, content.ColorNames.Count);
        Assert.Equal(Enum.GetValues<SurveyColor>().Length, content.ColorIntroductionStories.Count);
        Assert.Equal(60, content.RecommendationDescriptions.Count);
        if (language == "pl")
        {
            Assert.NotNull(content.ReportReflection);
            Assert.NotEmpty(content.ReportReflection.Paragraphs);
            Assert.Equal(Enum.GetValues<SurveyColor>().Length, content.ColorReflectionPrompts.Count);
            Assert.All(content.ColorReflectionPrompts.Values, prompts =>
                Assert.All(prompts, prompt => Assert.False(string.IsNullOrWhiteSpace(prompt))));
        }
        else
        {
            Assert.Null(content.ReportReflection);
            Assert.Empty(content.ColorReflectionPrompts);
        }
        var english = await MindColorsTestContent.Provider.LoadAsync("en");
        Assert.Equal(english.PageTexts.Keys.Order(StringComparer.Ordinal),
            content.PageTexts.Keys.Order(StringComparer.Ordinal));
        Assert.All(content.PageTexts.Keys, key => Assert.Null(resources.GetString(key, culture)));
        Assert.Null(resources.GetString("ColorRed", culture));
        Assert.Null(resources.GetString("ColorIntroductionBookTitle", culture));
    }

    [Fact]
    public async Task SurveyDefinitionIsLanguageIndependentWhileTraitTextIsLocalized()
    {
        var polish = await MindColorsTestContent.Provider.LoadAsync("pl");
        var english = await MindColorsTestContent.Provider.LoadAsync("en");

        Assert.Equal(
            polish.Definition.Rows.SelectMany(row => row.Traits.Select(trait =>
                    (RowId: row.Id, TraitId: trait.Id, trait.Color)))
                .OrderBy(item => item.RowId, StringComparer.Ordinal)
                .ThenBy(item => item.TraitId, StringComparer.Ordinal),
            english.Definition.Rows.SelectMany(row => row.Traits.Select(trait =>
                    (RowId: row.Id, TraitId: trait.Id, trait.Color)))
                .OrderBy(item => item.RowId, StringComparer.Ordinal)
                .ThenBy(item => item.TraitId, StringComparer.Ordinal));
        var traitId = polish.Definition.Rows[0].Traits[0].Id;
        Assert.NotEqual(polish.TraitTexts[traitId], english.TraitTexts[traitId]);
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task JsonContentPreservesSurveyResultsAndSavedReport(string language)
    {
        var content = await MindColorsTestContent.Provider.LoadAsync(language);
        Assert.All(content.RecommendationDescriptions.Values, weights =>
        {
            Assert.False(string.IsNullOrWhiteSpace(weights["3"]));
            Assert.False(string.IsNullOrWhiteSpace(weights["4"]));
        });

        var flow = CompleteSurvey(content);
        var selections = SurveyRecommendationSelector.Select(flow);
        var recommendations = SurveyRecommendations.Localize(selections, flow.Definition, content);
        var snapshot = SurveyReportSnapshot.Create(flow);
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

        Assert.All(loads, content => Assert.Same(loads[0], content));
        Assert.NotSame(loads[0], ukrainian);
        Assert.NotEqual(loads[0].PageTexts["SurveyTitle"], ukrainian.PageTexts["SurveyTitle"]);
    }

    [Fact]
    public async Task CachedPageContentCollectionsCannotBeMutated()
    {
        var content = await MindColorsTestContent.Provider.LoadAsync("en");
        var row = content.Definition.Rows[0];
        var weights = content.RecommendationDescriptions.First().Value;

        Assert.Throws<NotSupportedException>(() => ((IList<SurveyRow>)content.Definition.Rows).Add(row));
        Assert.Throws<NotSupportedException>(() => ((IList<SurveyTrait>)row.Traits).Add(row.Traits[0]));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)content.TraitTexts).Add("extra", "text"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)content.PageTexts).Add("extra", "text"));
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary<string, IReadOnlyDictionary<string, string>>)content.RecommendationDescriptions)
                .Add("extra", weights));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)weights).Add("5", "text"));
        var polish = await MindColorsTestContent.Provider.LoadAsync("pl");
        Assert.Throws<NotSupportedException>(() =>
            ((IList<string>)polish.ColorReflectionPrompts[SurveyColor.Red]).Add("extra"));
    }

    [Fact]
    public async Task JsonLocalizerFormatsPageTextAndRejectsMissingTranslations()
    {
        var content = await MindColorsTestContent.Provider.LoadAsync("pl");
        var localizer = new SurveyJsonLocalizer(content.PageTexts, CultureInfo.GetCultureInfo("pl"));

        Assert.Equal("Zestaw cech 4", localizer["SurveyRowLabel", 4].Value);
        Assert.Throws<InvalidDataException>(() => localizer["MissingMindColorsText"]);
    }

    [Fact]
    public async Task MissingPageFileFailsExplicitly()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var provider = new MindColorsPageContentProvider(directory);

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
            var provider = new MindColorsPageContentProvider(directory);

            await Assert.ThrowsAsync<JsonException>(() => provider.LoadAsync("en"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SurveyFlowState CompleteSurvey(MindColorsPageContent content)
    {
        var flow = new SurveyFlowState();
        flow.StartOrResume(content.Language, content);
        foreach (var row in content.Definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.OrderBy(trait => trait.Color).Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        return flow;
    }
}
