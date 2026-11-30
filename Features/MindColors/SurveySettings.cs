using Microsoft.Extensions.Options;

namespace MindColors.Features.MindColors;

public sealed class SurveySettings
{
    public bool ShuffleOrder { get; set; }
}

public sealed class SurveyDefinitionProvider(
    IWebHostEnvironment environment,
    IOptionsMonitor<SurveySettings> settings)
{
    public SurveyDefinition Load(string cultureName)
    {
        var filePath = SurveyDataLoader.GetDataFilePath(
            Path.Combine(environment.ContentRootPath, "Features", "MindColors", "Data"),
            cultureName);

        var definition = SurveyDataLoader.Load(filePath);
        return settings.CurrentValue.ShuffleOrder
            ? SurveyRandomizer.Apply(definition, enabled: true)
            : SurveyAlphabetizer.Apply(definition);
    }
}
