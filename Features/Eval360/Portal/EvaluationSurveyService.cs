#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Portal;

public sealed record SurveyRatingOptionDto(
    Guid Id,
    int Value,
    int DisplayOrder,
    RatingLevelKind Kind,
    string Label,
    string? Description);

public sealed record SurveyBehaviorDto(
    Guid Id,
    int DisplayOrder,
    string Description);

public sealed record SurveyCompetencyDto(
    Guid Id,
    CompetencyType Type,
    int DisplayOrder,
    string Name,
    string? Description,
    IReadOnlyList<SurveyBehaviorDto> Behaviors);

public sealed record EvaluationSurveyViewDto(
    Guid AssignmentId,
    Guid AccessCode,
    string EvaluatorName,
    string AssessedFullName,
    string? Department,
    string? Position,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    Eval360SurveyStatus Status,
    IReadOnlyList<SurveyRatingOptionDto> RatingOptions,
    IReadOnlyList<SurveyCompetencyDto> Competencies,
    IReadOnlyDictionary<Guid, Guid> ExistingAnswers,
    string? StrengthsComment = null,
    string? DevelopmentAreasComment = null);

public sealed class EvaluationSurveyService(IEval360DbContextFactory dbFactory)
{
    public async Task<EvaluationSurveyViewDto?> GetSurveyAsync(
        Guid accessCode,
        Guid assignmentId,
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        if (accessCode == Guid.Empty || assignmentId == Guid.Empty)
        {
            return null;
        }

        var lang = NormalizeLanguage(languageCode);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await LoadAuthorizedAssignmentAsync(db, accessCode, assignmentId, cancellationToken);
        if (assignment is null)
        {
            return null;
        }

        var ratingLevels = await db.RatingLevels
            .AsNoTracking()
            .Include(r => r.Translations)
            .OrderBy(r => r.DisplayOrder)
            .ThenBy(r => r.Value)
            .ToListAsync(cancellationToken);

        var ratingOptions = ratingLevels.Select(r =>
        {
            var tr = PickTranslation(r.Translations, lang, t => t.LanguageCode);
            return new SurveyRatingOptionDto(
                r.Id,
                r.Value,
                r.DisplayOrder,
                r.Kind,
                tr?.Label ?? r.Value.ToString(),
                tr?.Description);
        }).ToList();

        var competencies = await LoadCompetenciesForDepartmentAsync(db, assignment.AssessedParticipant.Department, cancellationToken);

        var competencyDtos = competencies.Select(c =>
        {
            var tr = PickTranslation(c.Translations, lang, t => t.LanguageCode);
            var behaviors = c.Behaviors
                .Where(b => !b.IsDeleted)
                .OrderBy(b => b.DisplayOrder)
                .Select(b =>
                {
                    var btr = PickTranslation(b.Translations, lang, t => t.LanguageCode);
                    return new SurveyBehaviorDto(b.Id, b.DisplayOrder, btr?.Description ?? string.Empty);
                })
                .ToList();

            return new SurveyCompetencyDto(
                c.Id,
                c.Type,
                c.DisplayOrder,
                tr?.Name ?? string.Empty,
                tr?.Description,
                behaviors);
        }).ToList();

        var existingAnswers = assignment.Answers
            .ToDictionary(a => a.BehaviorId, a => a.RatingLevelId);

        var relTr = PickTranslation(assignment.Relation.Translations, lang, t => t.LanguageCode);

        return new EvaluationSurveyViewDto(
            assignment.Id,
            accessCode,
            assignment.EvaluatorName,
            assignment.AssessedParticipant.FullName,
            assignment.AssessedParticipant.Department,
            assignment.AssessedParticipant.Position,
            relTr?.Name ?? string.Empty,
            assignment.Relation.IsBoss,
            assignment.Relation.IsSelfEsteem,
            assignment.Status,
            ratingOptions,
            competencyDtos,
            existingAnswers,
            assignment.StrengthsComment,
            assignment.DevelopmentAreasComment);
    }

    public async Task<Result<Eval360SurveyStatus>> SaveAnswersAsync(
        Guid accessCode,
        Guid assignmentId,
        IReadOnlyDictionary<Guid, Guid> answersByBehaviorId,
        bool submit,
        string? strengthsComment = null,
        string? developmentAreasComment = null,
        CancellationToken cancellationToken = default)
    {
        if (accessCode == Guid.Empty || assignmentId == Guid.Empty)
        {
            return Result<Eval360SurveyStatus>.Failure("Nieprawidłowy identyfikator ankiety lub kodu dostępu.");
        }

        var normalizedStrengths = string.IsNullOrWhiteSpace(strengthsComment) ? null : strengthsComment.Trim();
        var normalizedDevelopment = string.IsNullOrWhiteSpace(developmentAreasComment) ? null : developmentAreasComment.Trim();

        if (normalizedStrengths is { Length: > 2000 })
        {
            return Result<Eval360SurveyStatus>.Failure("Pole „Silne strony” może mieć maksymalnie 2000 znaków.");
        }

        if (normalizedDevelopment is { Length: > 2000 })
        {
            return Result<Eval360SurveyStatus>.Failure("Pole „Obszary rozwojowe” może mieć maksymalnie 2000 znaków.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await LoadAuthorizedAssignmentAsync(db, accessCode, assignmentId, cancellationToken);
        if (assignment is null)
        {
            return Result<Eval360SurveyStatus>.Failure("Nie znaleziono ankiety dla podanego kodu dostępu.");
        }

        if (assignment.Status == Eval360SurveyStatus.Completed)
        {
            return Result<Eval360SurveyStatus>.Failure("Ta ankieta została już ukończona i nie może być edytowana.");
        }

        var competencies = await LoadCompetenciesForDepartmentAsync(db, assignment.AssessedParticipant.Department, cancellationToken);
        var validBehaviorIds = competencies
            .SelectMany(c => c.Behaviors.Where(b => !b.IsDeleted))
            .Select(b => b.Id)
            .ToHashSet();

        var validRatingLevelIds = (await db.RatingLevels
                .AsNoTracking()
                .Select(r => r.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var filteredAnswers = new Dictionary<Guid, Guid>();
        foreach (var (behaviorId, ratingLevelId) in answersByBehaviorId)
        {
            if (validBehaviorIds.Contains(behaviorId) && validRatingLevelIds.Contains(ratingLevelId))
            {
                filteredAnswers[behaviorId] = ratingLevelId;
            }
        }

        if (submit)
        {
            var missingCount = validBehaviorIds.Count(id => !filteredAnswers.ContainsKey(id));
            if (missingCount > 0)
            {
                return Result<Eval360SurveyStatus>.Failure(
                    $"Aby wysłać ocenę, odpowiedz na wszystkie zachowania (pozostało: {missingCount}).");
            }
        }

        var now = DateTimeOffset.UtcNow;
        var existingByBehavior = assignment.Answers.ToDictionary(a => a.BehaviorId);

        foreach (var (behaviorId, ratingLevelId) in filteredAnswers)
        {
            if (existingByBehavior.TryGetValue(behaviorId, out var existing))
            {
                existing.RatingLevelId = ratingLevelId;
                existing.UpdatedUtc = now;
            }
            else
            {
                db.EvaluationAnswers.Add(new EvaluationAnswer
                {
                    Id = Guid.NewGuid(),
                    ParticipantEvaluatorId = assignment.Id,
                    BehaviorId = behaviorId,
                    RatingLevelId = ratingLevelId,
                    UpdatedUtc = now
                });
            }
        }

        assignment.StrengthsComment = normalizedStrengths;
        assignment.DevelopmentAreasComment = normalizedDevelopment;
        assignment.Status = submit
            ? Eval360SurveyStatus.Completed
            : filteredAnswers.Count > 0 || normalizedStrengths is not null || normalizedDevelopment is not null
                ? Eval360SurveyStatus.InProgress
                : Eval360SurveyStatus.Pending;

        await db.SaveChangesAsync(cancellationToken);
        return Result<Eval360SurveyStatus>.Success(assignment.Status);
    }

    public async Task<Result<bool>> ResetSurveyAsync(
        Guid accessCode,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (accessCode == Guid.Empty || assignmentId == Guid.Empty)
        {
            return Result<bool>.Failure("Nieprawidłowy identyfikator ankiety lub kodu dostępu.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var assignment = await LoadAuthorizedAssignmentAsync(db, accessCode, assignmentId, cancellationToken);
        if (assignment is null)
        {
            return Result<bool>.Failure("Nie znaleziono ankiety dla podanego kodu dostępu.");
        }

        if (assignment.Answers.Count > 0)
        {
            db.EvaluationAnswers.RemoveRange(assignment.Answers);
        }

        assignment.StrengthsComment = null;
        assignment.DevelopmentAreasComment = null;
        assignment.Status = Eval360SurveyStatus.Pending;

        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    public Task<int> FillAllIncompleteRandomAsync(CancellationToken cancellationToken = default)
        => FillIncompleteRandomAsync(accessCode: null, cancellationToken);

    public Task<int> FillPortalIncompleteRandomAsync(Guid accessCode, CancellationToken cancellationToken = default)
        => FillIncompleteRandomAsync(accessCode, cancellationToken);

    private async Task<int> FillIncompleteRandomAsync(Guid? accessCode, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        string? targetIdentityKey = null;
        if (accessCode is Guid code)
        {
            var invitation = await db.EvaluatorInvitations
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.AccessCode == code, cancellationToken);
            if (invitation is null)
            {
                return 0;
            }

            targetIdentityKey = BuildIdentityKey(invitation.EvaluatorEmail, invitation.EvaluatorName);
        }

        var incompleteAssignments = await db.ParticipantEvaluators
            .Include(e => e.AssessedParticipant)
            .Include(e => e.Answers)
            .Where(e => !e.AssessedParticipant.IsDeleted && e.Status != Eval360SurveyStatus.Completed)
            .ToListAsync(cancellationToken);

        if (targetIdentityKey is not null)
        {
            incompleteAssignments = incompleteAssignments
                .Where(e => BuildIdentityKey(e.EvaluatorEmail, e.EvaluatorName) == targetIdentityKey)
                .ToList();
        }

        if (incompleteAssignments.Count == 0)
        {
            return 0;
        }

        var preferredLevels = await db.RatingLevels
            .AsNoTracking()
            .Where(r => r.Kind == RatingLevelKind.Standard && r.Value >= 3 && r.Value <= 5)
            .ToListAsync(cancellationToken);

        if (preferredLevels.Count == 0)
        {
            preferredLevels = await db.RatingLevels
                .AsNoTracking()
                .Where(r => r.Kind == RatingLevelKind.Standard)
                .ToListAsync(cancellationToken);
        }

        if (preferredLevels.Count == 0)
        {
            return 0;
        }

        var allCompetencies = await db.Competencies
            .AsNoTracking()
            .Include(c => c.Behaviors)
            .Include(c => c.CompetencyDepartments)
                .ThenInclude(cd => cd.Department)
            .ToListAsync(cancellationToken);

        string[] sampleStrengths =
        [
            "Wysoka inicjatywa, otwarta komunikacja i konsekwentne wspieranie zespołu w codziennych zadaniach.",
            "Rzetelność, bardzo dobra organizacja pracy oraz budowanie pozytywnej atmosfery współpracy.",
            "Spokój pod presją czasu, dzielenie się wiedzą i skupienie na konstruktywnych rozwiązaniach."
        ];

        string[] sampleDevelopmentAreas =
        [
            "Warto częściej delegować zadania i wcześniej sygnalizować potencjalne ryzyka projektowe.",
            "Większy nacisk na krótkie podsumowania ustaleń po spotkaniach międzyzespołowych.",
            "Dalsze rozwijanie nawyku regularnego zbierania informacji zwrotnej od partnerów z innych działów."
        ];

        foreach (var assignment in incompleteAssignments)
        {
            var deptName = assignment.AssessedParticipant.Department?.Trim();
            var matchingCompetencies = string.IsNullOrWhiteSpace(deptName)
                ? allCompetencies
                : allCompetencies
                    .Where(c => c.CompetencyDepartments.Any(cd =>
                        cd.Department is not null
                        && !cd.Department.IsDeleted
                        && string.Equals(cd.Department.Name, deptName, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

            if (matchingCompetencies.Count == 0)
            {
                matchingCompetencies = allCompetencies;
            }

            if (assignment.Answers.Count > 0)
            {
                db.EvaluationAnswers.RemoveRange(assignment.Answers);
            }

            foreach (var behavior in matchingCompetencies.SelectMany(c => c.Behaviors.Where(b => !b.IsDeleted)))
            {
                var chosen = preferredLevels[Random.Shared.Next(preferredLevels.Count)];
                db.EvaluationAnswers.Add(new EvaluationAnswer
                {
                    Id = Guid.NewGuid(),
                    ParticipantEvaluatorId = assignment.Id,
                    BehaviorId = behavior.Id,
                    RatingLevelId = chosen.Id
                });
            }

            if (string.IsNullOrWhiteSpace(assignment.StrengthsComment))
            {
                assignment.StrengthsComment = sampleStrengths[Random.Shared.Next(sampleStrengths.Length)];
            }

            if (string.IsNullOrWhiteSpace(assignment.DevelopmentAreasComment))
            {
                assignment.DevelopmentAreasComment = sampleDevelopmentAreas[Random.Shared.Next(sampleDevelopmentAreas.Length)];
            }

            assignment.Status = Eval360SurveyStatus.Completed;
        }

        await db.SaveChangesAsync(cancellationToken);
        return incompleteAssignments.Count;
    }

    private static async Task<ParticipantEvaluator?> LoadAuthorizedAssignmentAsync(
        Eval360DbContext db,
        Guid accessCode,
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var invitation = await db.EvaluatorInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccessCode == accessCode, cancellationToken);

        if (invitation is null)
        {
            return null;
        }

        var assignment = await db.ParticipantEvaluators
            .Include(e => e.AssessedParticipant)
            .Include(e => e.Relation)
                .ThenInclude(r => r.Translations)
            .Include(e => e.Answers)
            .FirstOrDefaultAsync(
                e => e.Id == assignmentId && !e.AssessedParticipant.IsDeleted,
                cancellationToken);

        if (assignment is null)
        {
            return null;
        }

        var invitationKey = BuildIdentityKey(invitation.EvaluatorEmail, invitation.EvaluatorName);
        var assignmentKey = BuildIdentityKey(assignment.EvaluatorEmail, assignment.EvaluatorName);

        return string.Equals(invitationKey, assignmentKey, StringComparison.OrdinalIgnoreCase)
            ? assignment
            : null;
    }

    private static async Task<List<Competency>> LoadCompetenciesForDepartmentAsync(
        Eval360DbContext db,
        string? departmentName,
        CancellationToken cancellationToken)
    {
        var allCompetencies = await db.Competencies
            .AsNoTracking()
            .Include(c => c.Translations)
            .Include(c => c.Behaviors)
                .ThenInclude(b => b.Translations)
            .Include(c => c.CompetencyDepartments)
                .ThenInclude(cd => cd.Department)
            .OrderBy(c => c.DisplayOrder)
            .ToListAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return allCompetencies.Where(c => c.Behaviors.Any(b => !b.IsDeleted)).ToList();
        }

        var normalizedDept = departmentName.Trim();
        var matching = allCompetencies
            .Where(c => c.Behaviors.Any(b => !b.IsDeleted)
                && c.CompetencyDepartments.Any(cd =>
                    cd.Department is not null
                    && !cd.Department.IsDeleted
                    && string.Equals(cd.Department.Name, normalizedDept, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return matching.Count > 0
            ? matching
            : allCompetencies.Where(c => c.Behaviors.Any(b => !b.IsDeleted)).ToList();
    }

    private static string BuildIdentityKey(string? email, string name) =>
        !string.IsNullOrWhiteSpace(email)
            ? $"email:{email.Trim().ToLowerInvariant()}"
            : $"name:{name.Trim().ToLowerInvariant()}";

    private static string NormalizeLanguage(string? languageCode) =>
        string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

    private static T? PickTranslation<T>(IReadOnlyList<T> items, string languageCode, Func<T, string> getCode)
        where T : class =>
        items.FirstOrDefault(t => getCode(t) == languageCode)
        ?? items.FirstOrDefault(t => getCode(t) == "pl")
        ?? items.FirstOrDefault();
}

