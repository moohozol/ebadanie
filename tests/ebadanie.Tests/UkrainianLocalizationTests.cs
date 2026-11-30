using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Xunit;

namespace MindColors.Tests;

public sealed class UkrainianLocalizationTests
{
    [Fact]
    public void UkrainianResourcesCoverAllDefaultKeysAndFormatArguments()
    {
        var resources = new ResourceManager("MindColors.LocalizationResource", typeof(LocalizationResource).Assembly);
        using var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        using var ukrainian = resources.GetResourceSet(CultureInfo.GetCultureInfo("uk"), true, false)!;

        foreach (DictionaryEntry item in defaults)
        {
            var key = (string)item.Key;
            var translated = ukrainian.GetString(key);
            Assert.False(string.IsNullOrWhiteSpace(translated), $"Missing Ukrainian translation: {key}");
            var expectedArguments = Regex.Matches((string)item.Value!, @"\{\d+\}")
                .Select(match => match.Value).OrderBy(value => value).ToArray();
            var actualArguments = Regex.Matches(translated!, @"\{\d+\}")
                .Select(match => match.Value).OrderBy(value => value).ToArray();
            Assert.Equal(expectedArguments, actualArguments);
        }
    }

    [Fact]
    public void RadzenControlsUseUkrainianTranslations()
    {
        var localizer = new ApplicationRadzenLocalizer();
        var culture = CultureInfo.GetCultureInfo("uk-UA");

        Assert.Equal("Скасувати", localizer.Get("Dialog_CancelText", culture));
        Assert.Equal("Немає даних для відображення.", localizer.Get("DataGrid_EmptyText", culture));
        Assert.Equal("Увійти", localizer.Get("Login_LoginText", culture));
        Assert.Equal("Сторінка {0} з {1} (елементів: {2})", localizer.Get("Pager_PagingSummaryFormat", culture));
    }
}
