#nullable enable

using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Ebadanie.Features.MindColors;

public sealed class SurveyDefinitionProvider
{
    private readonly string _dataDirectory;
    private readonly ConcurrentDictionary<string, Lazy<Task<SurveyDefinition>>> _definitions = new(StringComparer.Ordinal);

    public SurveyDefinitionProvider(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _dataDirectory = Path.GetFullPath(dataDirectory);
    }

    public async Task<SurveyDefinition> LoadAsync(string cultureName, CancellationToken cancellationToken = default)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        var lazyDefinition = _definitions.GetOrAdd(language, CreateDefinitionTask);
        var definition = await lazyDefinition.Value.WaitAsync(cancellationToken);

        return definition.ShuffleOrder
            ? SurveyRandomizer.Apply(definition, enabled: true)
            : definition;
    }

    private Lazy<Task<SurveyDefinition>> CreateDefinitionTask(string language) =>
        new(
            () =>
            {
                var path = SurveyDataLoader.GetDataFilePath(_dataDirectory, language);
                var definition = SurveyDataLoader.Load(path);
                if (!string.Equals(definition.Language, language, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"MindColors JSON file '{path}' contains '{definition.Language}' content, not '{language}'.");
                }

                return Task.FromResult(definition.ShuffleOrder
                    ? definition
                    : SurveyAlphabetizer.Apply(definition));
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
