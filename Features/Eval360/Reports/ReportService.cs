#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Reports;

public sealed record ReportCandidateDto(
    Guid ParticipantId,
    string FullName,
    string? Email,
    string? Department,
    string? Position,
    Eval360SurveyStatus SelfAssessmentStatus,
    int CompletedSurveysCount,
    int TotalSurveysCount);

public sealed record ReportRelationSummaryDto(
    Guid RelationId,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    int CompletedCount,
    int TotalCount,
    double? AverageScore,
    int StandardAnswersCount,
    int RefusalCount,
    int UnableToObserveCount);

public sealed record ReportBehaviorRowDto(
    Guid BehaviorId,
    int DisplayOrder,
    string Description,
    double? SelfAssessmentAverage,
    double? EnvironmentAverage,
    int StandardAnswersCount,
    int RefusalCount,
    int UnableToObserveCount,
    IReadOnlyDictionary<Guid, double?> ScoresByRelation);

public sealed record ReportCompetencyRowDto(
    Guid CompetencyId,
    int DisplayOrder,
    string Name,
    CompetencyType Type,
    double? SelfAssessmentAverage,
    double? EnvironmentAverage,
    int StandardAnswersCount,
    int RefusalCount,
    int UnableToObserveCount,
    IReadOnlyDictionary<Guid, double?> ScoresByRelation,
    IReadOnlyList<ReportBehaviorRowDto> Behaviors);

public sealed record ReportQualitativeEntryDto(
    string AssessedFullName,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    string? StrengthsComment,
    string? DevelopmentAreasComment);

public sealed record Eval360ReportDto(
    bool IsGroupReport,
    IReadOnlyList<ReportCandidateDto> SelectedParticipants,
    int CompletedSurveysCount,
    int TotalSurveysCount,
    int MaxStandardRatingValue,
    double? SelfAssessmentAverage,
    int SelfAssessmentAnswersCount,
    double? EnvironmentAverage,
    int EnvironmentAnswersCount,
    int StandardAnswersCount,
    int RefusalCount,
    int UnableToObserveCount,
    IReadOnlyList<ReportRelationSummaryDto> RelationSummaries,
    IReadOnlyList<ReportCompetencyRowDto> Competencies,
    IReadOnlyList<ReportQualitativeEntryDto> QualitativeEntries);

public sealed class ReportService(IEval360DbContextFactory dbFactory)
{
    public async Task<IReadOnlyList<ReportCandidateDto>> GetCandidatesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var participants = await db.AssessedParticipants
            .AsNoTracking()
            .Include(p => p.Evaluators)
                .ThenInclude(e => e.Relation)
            .Where(p => !p.IsDeleted && p.Evaluators.Any(e => e.Relation.IsSelfEsteem))
            .ToListAsync(cancellationToken);

        return participants
            .Select(p =>
            {
                var selfEvaluator = p.Evaluators.First(e => e.Relation.IsSelfEsteem);
                return new ReportCandidateDto(
                    p.Id,
                    p.FullName,
                    p.Email,
                    p.Department,
                    p.Position,
                    selfEvaluator.Status,
                    p.Evaluators.Count(e => e.Status == Eval360SurveyStatus.Completed),
                    p.Evaluators.Count);
            })
            .OrderBy(p => string.IsNullOrWhiteSpace(p.Department) ? 1 : 0)
            .ThenBy(p => p.Department?.Trim() ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => ExtractLastName(p.FullName), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<Eval360ReportDto>> BuildReportAsync(
        IReadOnlyCollection<Guid> participantIds,
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        if (participantIds is null || participantIds.Count == 0)
        {
            return Result<Eval360ReportDto>.Failure("Zaznacz co najmniej jedną osobę, aby wygenerować raport.");
        }

        var normalizedLanguage = languageCode.Trim().ToLowerInvariant();
        var idSet = participantIds.ToHashSet();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var participants = await db.AssessedParticipants
            .AsNoTracking()
            .Include(p => p.Evaluators)
                .ThenInclude(e => e.Relation)
                    .ThenInclude(r => r.Translations)
            .Include(p => p.Evaluators)
                .ThenInclude(e => e.Answers)
                    .ThenInclude(a => a.RatingLevel)
            .Where(p => !p.IsDeleted
                        && idSet.Contains(p.Id)
                        && p.Evaluators.Any(e => e.Relation.IsSelfEsteem))
            .ToListAsync(cancellationToken);

        if (participants.Count == 0)
        {
            return Result<Eval360ReportDto>.Failure("Nie znaleziono wybranych uczestników z przypisaną samooceną.");
        }

        var orderedParticipants = participants
            .OrderBy(p => string.IsNullOrWhiteSpace(p.Department) ? 1 : 0)
            .ThenBy(p => p.Department?.Trim() ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => ExtractLastName(p.FullName), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var candidateDtos = orderedParticipants
            .Select(p =>
            {
                var selfEvaluator = p.Evaluators.First(e => e.Relation.IsSelfEsteem);
                return new ReportCandidateDto(
                    p.Id,
                    p.FullName,
                    p.Email,
                    p.Department,
                    p.Position,
                    selfEvaluator.Status,
                    p.Evaluators.Count(e => e.Status == Eval360SurveyStatus.Completed),
                    p.Evaluators.Count);
            })
            .ToList();

        var allEvaluators = orderedParticipants.SelectMany(p => p.Evaluators).ToList();
        var completedEvaluators = allEvaluators
            .Where(e => e.Status == Eval360SurveyStatus.Completed)
            .ToList();

        var relations = await db.Relations
            .AsNoTracking()
            .Include(r => r.Translations)
            .OrderBy(r => r.DisplayOrder)
            .ToListAsync(cancellationToken);

        var presentRelationIds = allEvaluators.Select(e => e.RelationId).ToHashSet();
        var activeRelations = relations.Where(r => presentRelationIds.Contains(r.Id)).ToList();

        var relationNames = activeRelations.ToDictionary(
            r => r.Id,
            r => ResolveRelationName(r, normalizedLanguage));

        var completedAnswers = completedEvaluators.SelectMany(e => e.Answers.Select(a => (Evaluator: e, Answer: a))).ToList();
        var maxStandardRatingValue = await db.RatingLevels
            .AsNoTracking()
            .Where(r => r.Kind == RatingLevelKind.Standard)
            .Select(r => (int?)r.Value)
            .MaxAsync(cancellationToken) ?? 5;

        var relationSummaries = activeRelations.Select(r =>
        {
            var relEvaluators = allEvaluators.Where(e => e.RelationId == r.Id).ToList();
            var relCompleted = relEvaluators.Where(e => e.Status == Eval360SurveyStatus.Completed).ToList();
            var relAnswers = relCompleted.SelectMany(e => e.Answers).ToList();
            var (avg, stdCount, refCount, unableCount) = AggregateAnswers(relAnswers);

            return new ReportRelationSummaryDto(
                r.Id,
                relationNames[r.Id],
                r.IsBoss,
                r.IsSelfEsteem,
                relCompleted.Count,
                relEvaluators.Count,
                avg,
                stdCount,
                refCount,
                unableCount);
        }).ToList();

        var competencies = await db.Competencies
            .AsNoTracking()
            .Include(c => c.Translations)
            .Include(c => c.Behaviors)
                .ThenInclude(b => b.Translations)
            .Include(c => c.CompetencyDepartments)
                .ThenInclude(cd => cd.Department)
            .OrderBy(c => c.DisplayOrder)
            .ToListAsync(cancellationToken);

        // Include competencies relevant to at least one selected participant (or answered in their evaluations)
        var answeredBehaviorIds = completedAnswers.Select(x => x.Answer.BehaviorId).ToHashSet();
        var relevantCompetencyIds = new HashSet<Guid>();
        foreach (var participant in orderedParticipants)
        {
            var deptName = participant.Department?.Trim();
            var matching = string.IsNullOrWhiteSpace(deptName)
                ? competencies
                : competencies
                    .Where(c => c.CompetencyDepartments.Any(cd =>
                        cd.Department is not null
                        && !cd.Department.IsDeleted
                        && string.Equals(cd.Department.Name, deptName, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            if (matching.Count == 0)
            {
                matching = competencies;
            }
            foreach (var c in matching)
            {
                relevantCompetencyIds.Add(c.Id);
            }
        }

        var relevantCompetencies = competencies
            .Where(c => relevantCompetencyIds.Contains(c.Id) || c.Behaviors.Any(b => answeredBehaviorIds.Contains(b.Id)))
            .OrderBy(c => c.DisplayOrder)
            .ToList();

        var competencyRows = relevantCompetencies.Select(c =>
        {
            var compTranslation = c.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage)
                ?? c.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
                ?? c.Translations.FirstOrDefault();

            var activeBehaviors = c.Behaviors
                .Where(b => !b.IsDeleted || answeredBehaviorIds.Contains(b.Id))
                .OrderBy(b => b.DisplayOrder)
                .ToList();

            var behaviorRows = activeBehaviors.Select(b =>
            {
                var bTranslation = b.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage)
                    ?? b.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
                    ?? b.Translations.FirstOrDefault();

                var bAnswers = completedAnswers.Where(x => x.Answer.BehaviorId == b.Id).ToList();
                var (_, bStd, bRef, bUnable) = AggregateAnswers(bAnswers.Select(x => x.Answer));
                var bSelfAvg = AggregateAnswers(bAnswers.Where(x => x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer)).Average;
                var bEnvAvg = AggregateAnswers(bAnswers.Where(x => !x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer)).Average;
                var bByRel = activeRelations.ToDictionary(
                    r => r.Id,
                    r => AggregateAnswers(bAnswers.Where(x => x.Evaluator.RelationId == r.Id).Select(x => x.Answer)).Average);

                return new ReportBehaviorRowDto(
                    b.Id,
                    b.DisplayOrder,
                    bTranslation?.Description ?? string.Empty,
                    bSelfAvg,
                    bEnvAvg,
                    bStd,
                    bRef,
                    bUnable,
                    bByRel);
            }).ToList();

            var behaviorIdSet = activeBehaviors.Select(b => b.Id).ToHashSet();
            var cAnswers = completedAnswers.Where(x => behaviorIdSet.Contains(x.Answer.BehaviorId)).ToList();
            var (_, cStd, cRef, cUnable) = AggregateAnswers(cAnswers.Select(x => x.Answer));
            var cSelfAvg = AggregateAnswers(cAnswers.Where(x => x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer)).Average;
            var cEnvAvg = AggregateAnswers(cAnswers.Where(x => !x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer)).Average;
            var cByRel = activeRelations.ToDictionary(
                r => r.Id,
                r => AggregateAnswers(cAnswers.Where(x => x.Evaluator.RelationId == r.Id).Select(x => x.Answer)).Average);

            return new ReportCompetencyRowDto(
                c.Id,
                c.DisplayOrder,
                compTranslation?.Name ?? string.Empty,
                c.Type,
                cSelfAvg,
                cEnvAvg,
                cStd,
                cRef,
                cUnable,
                cByRel,
                behaviorRows);
        }).ToList();

        var qualitativeEntries = orderedParticipants
            .SelectMany(p => p.Evaluators
                .Where(e => e.Status == Eval360SurveyStatus.Completed
                            && (!string.IsNullOrWhiteSpace(e.StrengthsComment) || !string.IsNullOrWhiteSpace(e.DevelopmentAreasComment)))
                .OrderBy(e => e.Relation.DisplayOrder)
                .ThenBy(e => e.DisplayOrder)
                .Select(e => new ReportQualitativeEntryDto(
                    p.FullName,
                    relationNames.TryGetValue(e.RelationId, out var rName)
                        ? rName
                        : ResolveRelationName(e.Relation, normalizedLanguage),
                    e.Relation.IsBoss,
                    e.Relation.IsSelfEsteem,
                    e.StrengthsComment,
                    e.DevelopmentAreasComment)))
            .ToList();

        var (_, overallStd, overallRef, overallUnable) = AggregateAnswers(completedAnswers.Select(x => x.Answer));
        var (selfAvg, selfStd, _, _) = AggregateAnswers(completedAnswers.Where(x => x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer));
        var (envAvg, envStd, _, _) = AggregateAnswers(completedAnswers.Where(x => !x.Evaluator.Relation.IsSelfEsteem).Select(x => x.Answer));

        return Result<Eval360ReportDto>.Success(new Eval360ReportDto(
            IsGroupReport: candidateDtos.Count > 1,
            SelectedParticipants: candidateDtos,
            CompletedSurveysCount: completedEvaluators.Count,
            TotalSurveysCount: allEvaluators.Count,
            MaxStandardRatingValue: maxStandardRatingValue,
            SelfAssessmentAverage: selfAvg,
            SelfAssessmentAnswersCount: selfStd,
            EnvironmentAverage: envAvg,
            EnvironmentAnswersCount: envStd,
            StandardAnswersCount: overallStd,
            RefusalCount: overallRef,
            UnableToObserveCount: overallUnable,
            RelationSummaries: relationSummaries,
            Competencies: competencyRows,
            QualitativeEntries: qualitativeEntries));
    }

    private static (double? Average, int StandardCount, int RefusalCount, int UnableToObserveCount) AggregateAnswers(
        IEnumerable<EvaluationAnswer> answers)
    {
        var list = answers.ToList();
        var std = list.Where(a => a.RatingLevel.Kind == RatingLevelKind.Standard).ToList();
        var refCount = list.Count(a => a.RatingLevel.Kind == RatingLevelKind.Refusal);
        var unableCount = list.Count(a => a.RatingLevel.Kind == RatingLevelKind.UnableToObserve);
        double? avg = std.Count == 0 ? null : Math.Round(std.Average(a => a.RatingLevel.Value), 2);
        return (avg, std.Count, refCount, unableCount);
    }

    private static string ResolveRelationName(Relation relation, string languageCode)
    {
        var translation = relation.Translations.FirstOrDefault(t => t.LanguageCode == languageCode)
            ?? relation.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
            ?? relation.Translations.FirstOrDefault();
        return translation?.Name ?? string.Empty;
    }

    private static string ExtractLastName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return string.Empty;
        }

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[^1] : fullName.Trim();
    }
}

