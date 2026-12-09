#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Infrastructure;

public static class Eval360Seeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task SeedAsync(
        Eval360DbContext db,
        string seedDataPath,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(seedDataPath) || !Directory.Exists(seedDataPath))
        {
            logger?.LogWarning("Eval360 seed data directory not found: {SeedDataPath}", seedDataPath);
            return;
        }

        await SeedLanguagesAsync(db, Path.Combine(seedDataPath, "languages.json"), cancellationToken);
        await SeedRatingLevelsAsync(db, Path.Combine(seedDataPath, "rating-scales.json"), cancellationToken);
        await SeedDepartmentsAsync(db, Path.Combine(seedDataPath, "departments.json"), cancellationToken);
        await SeedCompetenciesAsync(db, Path.Combine(seedDataPath, "competencies.json"), cancellationToken);
        await SeedRelationsAsync(db, Path.Combine(seedDataPath, "relations.json"), cancellationToken);
        await SeedParticipantsAsync(db, Path.Combine(seedDataPath, "participants.json"), cancellationToken);
    }

    private static async Task SeedLanguagesAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.SupportedLanguages.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedLanguageItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        foreach (var item in items)
        {
            db.SupportedLanguages.Add(new SupportedLanguage
            {
                Code = item.Code.Trim().ToLowerInvariant(),
                Name = item.Name.Trim(),
                IsDefault = item.IsDefault,
                DisplayOrder = item.DisplayOrder
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedRatingLevelsAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.RatingLevels.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedRatingLevelItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        foreach (var item in items)
        {
            var level = new RatingLevel
            {
                Id = Guid.NewGuid(),
                Value = item.Value,
                DisplayOrder = item.DisplayOrder,
                Kind = item.Kind,
                Translations = item.Translations.Select(t => new RatingLevelTranslation
                {
                    LanguageCode = t.LanguageCode.Trim().ToLowerInvariant(),
                    Label = t.Label.Trim(),
                    Description = string.IsNullOrWhiteSpace(t.Description) ? null : t.Description.Trim()
                }).ToList()
            };

            db.RatingLevels.Add(level);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedDepartmentsAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.Departments.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedDepartmentItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        foreach (var item in items)
        {
            db.Departments.Add(new Department
            {
                Id = Guid.NewGuid(),
                DisplayOrder = item.DisplayOrder,
                Name = item.Name.Trim()
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedCompetenciesAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.Competencies.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedCompetencyItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        var departmentsByName = (await db.Departments.ToListAsync(cancellationToken))
            .ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            var competency = new Competency
            {
                Id = Guid.NewGuid(),
                Type = item.Type,
                DisplayOrder = item.DisplayOrder,
                Translations = item.Translations.Select(t => new CompetencyTranslation
                {
                    LanguageCode = t.LanguageCode.Trim().ToLowerInvariant(),
                    Name = t.Name.Trim(),
                    Description = string.IsNullOrWhiteSpace(t.Description) ? null : t.Description.Trim()
                }).ToList(),
                Behaviors = item.Behaviors.Select(b => new Behavior
                {
                    Id = Guid.NewGuid(),
                    DisplayOrder = b.DisplayOrder,
                    Translations = b.Translations.Select(bt => new BehaviorTranslation
                    {
                        LanguageCode = bt.LanguageCode.Trim().ToLowerInvariant(),
                        Description = bt.Description.Trim()
                    }).ToList()
                }).ToList()
            };

            if (item.Departments is { Count: > 0 })
            {
                foreach (var deptName in item.Departments.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (departmentsByName.TryGetValue(deptName.Trim(), out var dept))
                    {
                        competency.CompetencyDepartments.Add(new CompetencyDepartment
                        {
                            DepartmentId = dept.Id
                        });
                    }
                }
            }

            db.Competencies.Add(competency);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedRelationsAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.Relations.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedRelationItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        foreach (var item in items)
        {
            db.Relations.Add(new Relation
            {
                Id = Guid.NewGuid(),
                DisplayOrder = item.DisplayOrder,
                IsBoss = item.IsBoss,
                IsSelfEsteem = item.IsSelfEsteem,
                Translations = item.Translations.Select(t => new RelationTranslation
                {
                    LanguageCode = t.LanguageCode.Trim().ToLowerInvariant(),
                    Name = t.Name.Trim(),
                    Description = string.IsNullOrWhiteSpace(t.Description) ? null : t.Description.Trim()
                }).ToList()
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedParticipantsAsync(
        Eval360DbContext db,
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath) || await db.AssessedParticipants.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(filePath);
        var items = await JsonSerializer.DeserializeAsync<List<SeedParticipantItem>>(stream, JsonOptions, cancellationToken);
        if (items is null || items.Count == 0)
        {
            return;
        }

        var relations = await db.Relations
            .Include(r => r.Translations)
            .ToListAsync(cancellationToken);
        var selfRelation = relations.FirstOrDefault(r => r.IsSelfEsteem);
        var bossRelation = relations.FirstOrDefault(r => r.IsBoss);
        var peerRelation = relations.FirstOrDefault(r => r.Translations.Any(t => string.Equals(t.Name, "Współpracownik", StringComparison.OrdinalIgnoreCase)));
        var subordinateRelation = relations.FirstOrDefault(r => r.Translations.Any(t => string.Equals(t.Name, "Podwładny", StringComparison.OrdinalIgnoreCase)));
        var otherRelation = relations.FirstOrDefault(r => r.Translations.Any(t => string.Equals(t.Name, "Inna relacja", StringComparison.OrdinalIgnoreCase)))
            ?? relations.FirstOrDefault(r => !r.IsSelfEsteem && !r.IsBoss);

        foreach (var item in items)
        {
            var participant = new AssessedParticipant
            {
                Id = Guid.NewGuid(),
                DisplayOrder = item.DisplayOrder,
                FullName = item.FullName.Trim(),
                Email = item.Email.Trim().ToLowerInvariant(),
                Department = string.IsNullOrWhiteSpace(item.Department) ? null : item.Department.Trim(),
                Position = string.IsNullOrWhiteSpace(item.Position) ? null : item.Position.Trim()
            };

            foreach (var eval in item.Evaluators)
            {
                var relation = eval.RelationKey.Trim().ToLowerInvariant() switch
                {
                    "self" => selfRelation,
                    "boss" => bossRelation,
                    "peer" => peerRelation ?? otherRelation,
                    "subordinate" => subordinateRelation ?? otherRelation,
                    _ => otherRelation
                };

                if (relation is null)
                {
                    continue;
                }

                participant.Evaluators.Add(new ParticipantEvaluator
                {
                    Id = Guid.NewGuid(),
                    RelationId = relation.Id,
                    DisplayOrder = eval.DisplayOrder,
                    EvaluatorName = eval.EvaluatorName.Trim(),
                    EvaluatorEmail = eval.EvaluatorEmail.Trim().ToLowerInvariant()
                });
            }

            db.AssessedParticipants.Add(participant);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private sealed record SeedLanguageItem(string Code, string Name, bool IsDefault, int DisplayOrder);

    private sealed record SeedRatingLevelItem(
        int Value,
        int DisplayOrder,
        List<SeedRatingTranslationItem> Translations,
        RatingLevelKind Kind = RatingLevelKind.Standard);

    private sealed record SeedRatingTranslationItem(string LanguageCode, string Label, string? Description);

    private sealed record SeedDepartmentItem(int DisplayOrder, string Name);

    private sealed record SeedCompetencyItem(
        CompetencyType Type,
        int DisplayOrder,
        List<SeedCompetencyTranslationItem> Translations,
        List<SeedBehaviorItem> Behaviors,
        List<string>? Departments = null);

    private sealed record SeedCompetencyTranslationItem(string LanguageCode, string Name, string? Description);

    private sealed record SeedBehaviorItem(int DisplayOrder, List<SeedBehaviorTranslationItem> Translations);

    private sealed record SeedBehaviorTranslationItem(string LanguageCode, string Description);

    private sealed record SeedRelationItem(
        int DisplayOrder,
        bool IsBoss,
        bool IsSelfEsteem,
        List<SeedRelationTranslationItem> Translations);

    private sealed record SeedRelationTranslationItem(string LanguageCode, string Name, string? Description);

    private sealed record SeedParticipantItem(
        int DisplayOrder,
        string FullName,
        string Email,
        string? Department,
        string? Position,
        List<SeedEvaluatorItem> Evaluators);

    private sealed record SeedEvaluatorItem(
        int DisplayOrder,
        string RelationKey,
        string EvaluatorName,
        string EvaluatorEmail);
}
