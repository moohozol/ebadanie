namespace MindColors.Features.MindColors;

public sealed class SurveySession
{
    private readonly SurveyDefinition _definition;
    private readonly Dictionary<string, SurveyRowAnswer> _answers;

    public SurveySession(SurveyDefinition definition)
    {
        SurveyDefinitionValidator.Validate(definition);
        _definition = definition;
        _answers = definition.Rows.ToDictionary(
            row => row.Id,
            row => new SurveyRowAnswer(row.Id, Array.Empty<string>(), false),
            StringComparer.Ordinal);
    }

    public SurveyRowAnswer GetAnswer(string rowId)
    {
        return _answers.TryGetValue(rowId, out var answer)
            ? answer
            : throw new ArgumentException($"Unknown survey row '{rowId}'.", nameof(rowId));
    }

    public void SetRanking(string rowId, IReadOnlyList<string> rankedTraitIds)
    {
        ArgumentNullException.ThrowIfNull(rankedTraitIds);
        var row = GetRow(rowId);
        var expectedIds = row.Traits.Select(trait => trait.Id).ToHashSet(StringComparer.Ordinal);

        if (rankedTraitIds.Count != row.Traits.Count ||
            rankedTraitIds.Distinct(StringComparer.Ordinal).Count() != rankedTraitIds.Count ||
            !rankedTraitIds.ToHashSet(StringComparer.Ordinal).SetEquals(expectedIds))
        {
            throw new ArgumentException("A ranking must include every trait in the row exactly once.", nameof(rankedTraitIds));
        }

        var current = _answers[rowId];
        if (!current.RankedTraitIds.SequenceEqual(rankedTraitIds, StringComparer.Ordinal))
        {
            _answers[rowId] = new SurveyRowAnswer(rowId, rankedTraitIds.ToArray(), false);
        }
        else
        {
            _answers[rowId] = current with { RankedTraitIds = rankedTraitIds.ToArray() };
        }
    }

    public void ConfirmRow(string rowId)
    {
        GetRow(rowId);
        var answer = _answers[rowId];
        if (answer.RankedTraitIds.Count != 4)
        {
            throw new InvalidOperationException($"Survey row '{rowId}' must be ranked before it can be confirmed.");
        }

        _answers[rowId] = answer with { IsConfirmed = true };
    }

    public SurveyResult CalculateResult()
    {
        return SurveyScoring.Calculate(_definition, _answers.Values);
    }

    private SurveyRow GetRow(string rowId)
    {
        return _definition.Rows.FirstOrDefault(row => string.Equals(row.Id, rowId, StringComparison.Ordinal))
            ?? throw new ArgumentException($"Unknown survey row '{rowId}'.", nameof(rowId));
    }
}
