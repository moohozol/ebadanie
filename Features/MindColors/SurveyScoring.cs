namespace MindColors.Features.MindColors;

public static class SurveyScoring
{
    private static readonly int[] Weights = [4, 3, 2, 1];

    public static SurveyScoreLevel GetLevel(double percentage)
    {
        if (!double.IsFinite(percentage) || percentage < 0 || percentage > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(percentage));
        }

        return percentage < 34 ? SurveyScoreLevel.Low
            : percentage <= 66 ? SurveyScoreLevel.Medium
            : SurveyScoreLevel.High;
    }

    public static SurveyResult Calculate(SurveyDefinition definition, IEnumerable<SurveyRowAnswer> answers)
    {
        SurveyDefinitionValidator.Validate(definition);
        ArgumentNullException.ThrowIfNull(answers);

        var answersByRow = answers.ToArray();
        if (answersByRow.Length != definition.Rows.Count ||
            answersByRow.Select(answer => answer.RowId).Distinct(StringComparer.Ordinal).Count() != answersByRow.Length)
        {
            throw new InvalidOperationException("Every survey row must have exactly one answer.");
        }

        var answersLookup = answersByRow.ToDictionary(answer => answer.RowId, StringComparer.Ordinal);
        if (!answersLookup.Keys.ToHashSet(StringComparer.Ordinal)
                .SetEquals(definition.Rows.Select(row => row.Id)))
        {
            throw new InvalidOperationException("Answers contain missing or unknown survey rows.");
        }

        var totals = Enum.GetValues<SurveyColor>().ToDictionary(color => color, _ => 0);
        foreach (var row in definition.Rows)
        {
            var answer = answersLookup[row.Id];
            if (!answer.IsConfirmed)
            {
                throw new InvalidOperationException($"Survey row '{row.Id}' has not been confirmed.");
            }

            var traitsById = row.Traits.ToDictionary(trait => trait.Id, StringComparer.Ordinal);
            if (answer.RankedTraitIds.Count != Weights.Length ||
                answer.RankedTraitIds.Distinct(StringComparer.Ordinal).Count() != Weights.Length ||
                !answer.RankedTraitIds.ToHashSet(StringComparer.Ordinal).SetEquals(traitsById.Keys))
            {
                throw new InvalidOperationException($"Survey row '{row.Id}' must rank each of its four traits exactly once.");
            }

            for (var index = 0; index < Weights.Length; index++)
            {
                totals[traitsById[answer.RankedTraitIds[index]].Color] += Weights[index];
            }
        }

        var orderedScores = totals
            .Select(score => (Color: score.Key, Points: score.Value))
            .OrderByDescending(score => score.Points)
            .ThenBy(score => score.Color)
            .ToArray();

        var scores = new List<SurveyColorScore>(orderedScores.Length);
        for (var index = 0; index < orderedScores.Length; index++)
        {
            var score = orderedScores[index];
            var rank = index > 0 && score.Points == orderedScores[index - 1].Points
                ? scores[index - 1].Rank
                : index + 1;
            scores.Add(new SurveyColorScore(
                score.Color,
                score.Points,
                score.Points / 60d * 100,
                rank));
        }

        SurveyColor? dominantColor = scores[0].Points > scores[1].Points
            ? scores[0].Color
            : null;

        return new SurveyResult(scores, dominantColor);
    }
}
