#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.Infrastructure;

public static class Eval180Seeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task SeedAsync(
        Eval180DbContext db,
        string seedDataPath,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(seedDataPath) || !Directory.Exists(seedDataPath))
        {
            logger?.LogWarning("Eval180 seed data directory not found: {SeedDataPath}", seedDataPath);
            return;
        }

        await SeedLanguagesAsync(db, Path.Combine(seedDataPath, "languages.json"), cancellationToken);
        await SeedRatingLevelsAsync(db, Path.Combine(seedDataPath, "rating-scales.json"), cancellationToken);
        await SeedCompetenciesAsync(db, Path.Combine(seedDataPath, "competencies.json"), cancellationToken);
        await SeedRelationsAsync(db, Path.Combine(seedDataPath, "relations.json"), cancellationToken);
    }

    private static async Task SeedLanguagesAsync(
        Eval180DbContext db,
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
        Eval180DbContext db,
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

    private static async Task SeedCompetenciesAsync(
        Eval180DbContext db,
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

            db.Competencies.Add(competency);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedRelationsAsync(
        Eval180DbContext db,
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

    private sealed record SeedLanguageItem(string Code, string Name, bool IsDefault, int DisplayOrder);

    private sealed record SeedRatingLevelItem(
        int Value,
        int DisplayOrder,
        List<SeedRatingTranslationItem> Translations,
        RatingLevelKind Kind = RatingLevelKind.Standard);

    private sealed record SeedRatingTranslationItem(string LanguageCode, string Label, string? Description);

    private sealed record SeedCompetencyItem(
        CompetencyType Type,
        int DisplayOrder,
        List<SeedCompetencyTranslationItem> Translations,
        List<SeedBehaviorItem> Behaviors);

    private sealed record SeedCompetencyTranslationItem(string LanguageCode, string Name, string? Description);

    private sealed record SeedBehaviorItem(int DisplayOrder, List<SeedBehaviorTranslationItem> Translations);

    private sealed record SeedBehaviorTranslationItem(string LanguageCode, string Description);

    private sealed record SeedRelationItem(
        int DisplayOrder,
        bool IsBoss,
        bool IsSelfEsteem,
        List<SeedRelationTranslationItem> Translations);

    private sealed record SeedRelationTranslationItem(string LanguageCode, string Name, string? Description);
}
