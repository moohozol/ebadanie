#nullable enable

namespace Ebadanie.Features.Eval180.Infrastructure;

public enum RatingLevelKind
{
    Standard = 0,
    Refusal = 1,
    UnableToObserve = 2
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
