#nullable enable

using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Ebadanie.Features.MindColors;

public sealed class MindColorsPageContentProvider
{
    private readonly string _dataDirectory;
    private readonly ConcurrentDictionary<string, Lazy<Task<MindColorsPageContent>>> _contents = new(StringComparer.Ordinal);

    public MindColorsPageContentProvider(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _dataDirectory = Path.GetFullPath(dataDirectory);
    }

    public async Task<MindColorsPageContent> LoadAsync(string cultureName, CancellationToken cancellationToken = default)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        var lazyContent = _contents.GetOrAdd(language, CreateContentTask);
        var content = await lazyContent.Value.WaitAsync(cancellationToken);

        return content.ShuffleOrder
            ? content with { Definition = SurveyRandomizer.Apply(content.Definition, enabled: true) }
            : content;
    }

    private Lazy<Task<MindColorsPageContent>> CreateContentTask(string language) =>
        new(
            () =>
            {
                var path = SurveyDataLoader.GetDataFilePath(_dataDirectory, language);
                var content = SurveyDataLoader.Load(path);
                if (!string.Equals(content.Language, language, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"MindColors JSON file '{path}' contains '{content.Language}' content, not '{language}'.");
                }

                return Task.FromResult(content.ShuffleOrder
                    ? content
                    : content with
                    {
                        Definition = SurveyAlphabetizer.Apply(content.Definition, content.TraitTexts, language)
                    });
            },
            LazyThreadSafetyMode.ExecutionAndPublication);
}

public sealed class SurveyJsonLocalizer
{
    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly CultureInfo _culture;

    public SurveyJsonLocalizer(
        IReadOnlyDictionary<string, string> texts,
        CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
        _culture = culture ?? CultureInfo.CurrentUICulture;
    }

    public LocalizedString this[string key] =>
        new(key, GetText(key), resourceNotFound: false);

    public LocalizedString this[string key, params object?[] arguments] =>
        new(key, string.Format(_culture, GetText(key), arguments), resourceNotFound: false);

    private string GetText(string key)
    {
        if (!_texts.TryGetValue(key, out var text))
        {
            throw new InvalidDataException(
                $"MindColors page translation '{key}' is missing for '{_culture.TwoLetterISOLanguageName}'.");
        }

        return text;
    }
}
