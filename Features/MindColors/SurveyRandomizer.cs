namespace MindColors.Features.MindColors;

public static class SurveyRandomizer
{
    public static SurveyDefinition Apply(SurveyDefinition definition, bool enabled)
    {
        return Apply(definition, enabled, Random.Shared);
    }

    public static SurveyDefinition Apply(SurveyDefinition definition, bool enabled, Random random)
    {
        SurveyDefinitionValidator.Validate(definition);
        if (!enabled)
        {
            return definition;
        }

        var rows = definition.Rows
            .Select(row => row with { Traits = Shuffle(row.Traits, random) })
            .ToArray();

        return definition with { Rows = Shuffle(rows, random) };
    }

    private static IReadOnlyList<T> Shuffle<T>(IReadOnlyList<T> values, Random random)
    {
        var shuffled = values.ToArray();
        for (var index = shuffled.Length - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (shuffled[index], shuffled[swapIndex]) = (shuffled[swapIndex], shuffled[index]);
        }

        return shuffled;
    }
}
