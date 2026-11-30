using System.Globalization;
using System.Text.Json;

namespace MindColors.Features.MindColors;

public sealed record SurveyRecommendationTrait(string Text, string Description);

public sealed record SurveyRecommendation(
    SurveyColor Color,
    int Weight,
    IReadOnlyList<SurveyRecommendationTrait> Traits);

public static class SurveyRecommendations
{
    public static IReadOnlyDictionary<string, Dictionary<string, string>> LoadDescriptions(
        string directory, SurveyDefinition definition)
    {
        var language = CultureInfo.GetCultureInfo(definition.Language).TwoLetterISOLanguageName;
        if (language is not ("pl" or "en" or "uk"))
        {
            throw new NotSupportedException($"Survey descriptions are not available for '{language}'.");
        }

        var path = Path.Combine(directory, $"descriptions.{language}.json");
        using var stream = File.OpenRead(path);
        var descriptions = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)
            ?? throw new InvalidDataException($"Survey descriptions in '{path}' are empty.");
        var traitIds = definition.Rows.SelectMany(row => row.Traits).Select(trait => trait.Id).ToHashSet(StringComparer.Ordinal);
        if (!traitIds.SetEquals(descriptions.Keys) ||
            descriptions.Values.Any(values => values is null ||
                !values.TryGetValue("3", out var three) || string.IsNullOrWhiteSpace(three) ||
                !values.TryGetValue("4", out var four) || string.IsNullOrWhiteSpace(four)))
        {
            throw new InvalidDataException($"Survey descriptions in '{path}' do not cover every trait and weight.");
        }

        return descriptions;
    }

    public static IReadOnlyList<SurveyRecommendation> Create(
        SurveyFlowState flow, IReadOnlyDictionary<string, Dictionary<string, string>> descriptions)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(descriptions);
        var result = flow.Result ?? throw new InvalidOperationException("The survey must be completed before creating recommendations.");
        var highScores = result.Scores.Where(score => SurveyScoring.GetLevel(score.Percentage) == SurveyScoreLevel.High).ToArray();
        var selected = highScores.Length > 0
            ? highScores
            : result.Scores.Where(score => score.Points == result.Scores[0].Points).ToArray();

        var weightedTraits = flow.Definition.Rows.SelectMany(row =>
        {
            var answer = flow.Session.GetAnswer(row.Id);
            var byId = row.Traits.ToDictionary(trait => trait.Id, StringComparer.Ordinal);
            return answer.RankedTraitIds.Select((id, index) => (Trait: byId[id], Weight: 4 - index));
        }).ToArray();

        return selected.Select(score =>
        {
            var traits = weightedTraits.Where(item => item.Trait.Color == score.Color).ToArray();
            var weight = traits.Any(item => item.Weight == 4) ? 4 : 3;
            var recommendations = traits.Where(item => item.Weight == weight)
                .Select(item => new SurveyRecommendationTrait(item.Trait.Text, descriptions[item.Trait.Id][weight.ToString(CultureInfo.InvariantCulture)]))
                .ToArray();
            if (recommendations.Length == 0)
            {
                throw new InvalidOperationException($"Recommended color '{score.Color}' has no traits ranked 4 or 3.");
            }

            return new SurveyRecommendation(score.Color, weight, recommendations);
        }).ToArray();
    }
}
