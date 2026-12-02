namespace Ebadanie.Features.MindColors;

public static class SurveyExampleReport
{
    public static SurveyFlowState CreateFlow(
        MindColorsPageContent content,
        SurveyColor featuredColor,
        Random random)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(random);
        if (!Enum.IsDefined(featuredColor))
        {
            throw new ArgumentOutOfRangeException(nameof(featuredColor));
        }

        var flow = new SurveyFlowState();
        flow.StartOrResume(content.Language, content);

        foreach (var row in content.Definition.Rows)
        {
            var featuredTrait = row.Traits.Single(trait => trait.Color == featuredColor);
            var otherTraits = SurveyRandomizer.Shuffle(
                row.Traits.Where(trait => trait.Color != featuredColor).ToArray(),
                random);
            var ranking = new[] { featuredTrait }.Concat(otherTraits).Select(trait => trait.Id).ToArray();
            flow.Session.SetRanking(row.Id, ranking);
            flow.Session.ConfirmRow(row.Id);
        }

        return flow;
    }
}
