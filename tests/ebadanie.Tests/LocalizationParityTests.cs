using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Xunit;

namespace Ebadanie.Tests;

public sealed class LocalizationParityTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("uk")]
    public void LocalizedResourcesCoverAllDefaultKeysAndFormatArguments(string language)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        using var defaults = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        using var localized = resources.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false)!;

        foreach (DictionaryEntry item in defaults)
        {
            var key = (string)item.Key;
            var translated = localized.GetString(key);
            Assert.False(string.IsNullOrWhiteSpace(translated), $"Missing '{language}' translation for key: {key}");

            var expectedArguments = Regex.Matches((string)item.Value!, @"\{\d+\}")
                .Select(match => match.Value)
                .OrderBy(value => value)
                .ToArray();
            var actualArguments = Regex.Matches(translated!, @"\{\d+\}")
                .Select(match => match.Value)
                .OrderBy(value => value)
                .ToArray();

            Assert.Equal(expectedArguments, actualArguments);
        }
    }
}
