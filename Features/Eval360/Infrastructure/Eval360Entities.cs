#nullable enable

namespace Ebadanie.Features.Eval360.Infrastructure;

public enum RatingLevelKind
{
    Standard = 0,
    Refusal = 1,
    UnableToObserve = 2
}

public enum CompetencyType
{
    Other = 0,
    Soft = 1,
    Technical = 2
}

public enum Eval360SurveyStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2
}

public sealed class SupportedLanguage
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public int DisplayOrder { get; set; }
}

public sealed class RatingLevel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Value { get; set; }
    public int DisplayOrder { get; set; }
    public RatingLevelKind Kind { get; set; } = RatingLevelKind.Standard;
    public bool IsDeleted { get; set; }
    public List<RatingLevelTranslation> Translations { get; set; } = [];
}

public sealed class RatingLevelTranslation
{
    public Guid RatingLevelId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public RatingLevel RatingLevel { get; set; } = null!;
}

public sealed class Competency
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public CompetencyType Type { get; set; } = CompetencyType.Other;
    public int DisplayOrder { get; set; }
    public bool IsDeleted { get; set; }
    public List<CompetencyTranslation> Translations { get; set; } = [];
    public List<Behavior> Behaviors { get; set; } = [];
    public List<CompetencyDepartment> CompetencyDepartments { get; set; } = [];
}

public sealed class Department
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsDeleted { get; set; }
    public List<CompetencyDepartment> CompetencyDepartments { get; set; } = [];
}

public sealed class CompetencyDepartment
{
    public Guid CompetencyId { get; set; }
    public Guid DepartmentId { get; set; }
    public Competency Competency { get; set; } = null!;
    public Department Department { get; set; } = null!;
}

public sealed class CompetencyTranslation
{
    public Guid CompetencyId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Competency Competency { get; set; } = null!;
}

public sealed class Behavior
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompetencyId { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsDeleted { get; set; }
    public Competency Competency { get; set; } = null!;
    public List<BehaviorTranslation> Translations { get; set; } = [];
}

public sealed class BehaviorTranslation
{
    public Guid BehaviorId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Behavior Behavior { get; set; } = null!;
}

public sealed class Relation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int DisplayOrder { get; set; }
    public bool IsBoss { get; set; }
    public bool IsSelfEsteem { get; set; }
    public bool IsDeleted { get; set; }
    public List<RelationTranslation> Translations { get; set; } = [];
}

public sealed class RelationTranslation
{
    public Guid RelationId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Relation Relation { get; set; } = null!;
}

public sealed class AssessedParticipant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Department { get; set; }
    public string? Position { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsDeleted { get; set; }
    public List<ParticipantEvaluator> Evaluators { get; set; } = [];
}

public sealed class ParticipantEvaluator
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssessedParticipantId { get; set; }
    public Guid RelationId { get; set; }
    public string EvaluatorName { get; set; } = string.Empty;
    public string? EvaluatorEmail { get; set; }
    public int DisplayOrder { get; set; }
    public Eval360SurveyStatus Status { get; set; } = Eval360SurveyStatus.Pending;
    public string? StrengthsComment { get; set; }
    public string? DevelopmentAreasComment { get; set; }
    public bool IsDeleted { get; set; }
    public AssessedParticipant AssessedParticipant { get; set; } = null!;
    public Relation Relation { get; set; } = null!;
    public List<EvaluationAnswer> Answers { get; set; } = [];
}

public sealed class EvaluationAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipantEvaluatorId { get; set; }
    public Guid BehaviorId { get; set; }
    public Guid RatingLevelId { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
    public ParticipantEvaluator ParticipantEvaluator { get; set; } = null!;
    public Behavior Behavior { get; set; } = null!;
    public RatingLevel RatingLevel { get; set; } = null!;
}

public sealed class EvaluatorInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccessCode { get; set; } = Guid.NewGuid();
    public string EvaluatorName { get; set; } = string.Empty;
    public string? EvaluatorEmail { get; set; }
    public DateTimeOffset? LastSentUtc { get; set; }
    public int SentCount { get; set; }
}
