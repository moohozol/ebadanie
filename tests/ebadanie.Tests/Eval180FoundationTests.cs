using Ebadanie.Features.Eval180.Competencies;
using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Features.Eval180.RatingLevels;
using Ebadanie.Features.Eval180.Relations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ebadanie.Tests;

public sealed class Eval180FoundationTests
{
    private static Eval180SessionDatabase CreateSessionDatabase()
    {
        var seedPath = Path.Combine(AppContext.BaseDirectory, "Features", "Eval180", "SeedData");
        var options = Options.Create(new Eval180StorageOptions
        {
            StorageMode = Eval180StorageOptions.SessionInMemoryMode,
            SeedDataPath = seedPath
        });

        return new Eval180SessionDatabase(options, NullLogger<Eval180SessionDatabase>.Instance);
    }

    [Fact]
    public async Task SessionDatabasesAreIsolatedAndSeededFromJson()
    {
        await using var sessionA = CreateSessionDatabase();
        await using var sessionB = CreateSessionDatabase();

        var ratingServiceA = new RatingLevelService(sessionA, new SaveRatingLevelValidator());
        var ratingServiceB = new RatingLevelService(sessionB, new SaveRatingLevelValidator());

        var initialA = await ratingServiceA.GetAllAsync("pl");
        Assert.Equal(7, initialA.Count);

        var addResult = await ratingServiceA.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 7,
            DisplayOrder = 7,
            LanguageCode = "pl",
            Label = "Poziom testowy"
        });
        Assert.True(addResult.IsSuccess);

        var afterAddA = await ratingServiceA.GetAllAsync("pl");
        var afterAddB = await ratingServiceB.GetAllAsync("pl");

        Assert.Equal(8, afterAddA.Count);
        Assert.Equal(7, afterAddB.Count);
    }

    [Fact]
    public async Task ResetDemoRestoresInitialSeedData()
    {
        await using var session = CreateSessionDatabase();
        var ratingService = new RatingLevelService(session, new SaveRatingLevelValidator());

        await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 7,
            DisplayOrder = 7,
            LanguageCode = "pl",
            Label = "Tymczasowy"
        });
        Assert.Equal(8, (await ratingService.GetAllAsync("pl")).Count);

        await session.ResetDemoAsync();

        var afterReset = await ratingService.GetAllAsync("pl");
        Assert.Equal(7, afterReset.Count);
        Assert.DoesNotContain(afterReset, x => x.Value == 7);
    }

    [Fact]
    public async Task SupportedLanguagesMatchFixedApplicationLanguages()
    {
        await using var session = CreateSessionDatabase();
        var langService = new LanguageService(session);

        var languages = await langService.GetAllAsync();
        Assert.Equal(["pl", "en", "uk"], languages.Select(x => x.Code).ToArray());
        Assert.Single(languages, x => x.IsDefault && x.Code == "pl");
    }

    [Fact]
    public async Task RatingLevelServiceRejectsUnsupportedLanguageAndManagesScaleLevels()
    {
        await using var session = CreateSessionDatabase();
        var ratingService = new RatingLevelService(session, new SaveRatingLevelValidator());

        var unsupportedLanguage = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 7,
            DisplayOrder = 7,
            LanguageCode = "de",
            Label = "Hervorragend"
        });
        Assert.False(unsupportedLanguage.IsSuccess);

        var seeded = await ratingService.GetAllAsync("pl");
        Assert.Equal(7, seeded.Count);
        Assert.Equal("Odmowa odpowiedzi", seeded.First(x => x.Value == 0).Label);
        Assert.Equal(RatingLevelKind.Refusal, seeded.First(x => x.Value == 0).Kind);
        Assert.Equal("Nigdy nie spełnia", seeded.First(x => x.Value == 1).Label);
        Assert.Equal("Czasami spełnia", seeded.First(x => x.Value == 3).Label);
        Assert.Equal(RatingLevelKind.Standard, seeded.First(x => x.Value == 3).Kind);
        Assert.Equal("Zawsze spełnia", seeded.First(x => x.Value == 5).Label);
        Assert.Equal("Nie mam opinii", seeded.First(x => x.Value == 6).Label);
        Assert.Equal(RatingLevelKind.UnableToObserve, seeded.First(x => x.Value == 6).Kind);

        var duplicateSpecialKind = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 8,
            DisplayOrder = 8,
            Kind = RatingLevelKind.Refusal,
            LanguageCode = "pl",
            Label = "Druga odmowa"
        });
        Assert.False(duplicateSpecialKind.IsSuccess);

        var duplicateResult = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 3,
            DisplayOrder = 7,
            LanguageCode = "pl",
            Label = "Duplikat"
        });
        Assert.False(duplicateResult.IsSuccess);

        var createResult = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 12,
            DisplayOrder = 12,
            LanguageCode = "pl",
            Label = "Dodatkowy poziom",
            Description = "Przykładowy poziom testowy."
        });
        Assert.True(createResult.IsSuccess);
        Assert.Equal(8, (await ratingService.GetAllAsync("pl")).Count);

        var deleteResult = await ratingService.DeleteAsync(createResult.Value.Id);
        Assert.True(deleteResult.IsSuccess);
        Assert.Equal(7, (await ratingService.GetAllAsync("pl")).Count);
    }

    [Fact]
    public void Eval180MenuEntryIsVisibleOnlyToAuthorizedUsers()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ebadanie.csproj")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);

        var layout = File.ReadAllText(Path.Combine(dir!.FullName, "Components", "Layout", "MainLayout.razor"));
        Assert.Contains("L[\"SidebarEval180\"]", layout);
        Assert.DoesNotContain("SidebarEval180Languages", layout);
        Assert.Matches(@"(?s)<AuthorizeView>\s*<Authorized>.*?SidebarEval180.*?</Authorized>\s*</AuthorizeView>", layout);
    }

    [Fact]
    public async Task DatabaseRejectsTranslationWithUnknownLanguageCode()
    {
        await using var session = CreateSessionDatabase();
        await using var db = await session.CreateDbContextAsync();

        db.RatingLevels.Add(new RatingLevel
        {
            Id = Guid.NewGuid(),
            Value = 7,
            DisplayOrder = 7,
            Translations =
            [
                new RatingLevelTranslation
                {
                    LanguageCode = "xx",
                    Label = "Nieznany język"
                }
            ]
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task CompetencyServiceSeedsCatalogAndEnforcesBusinessRules()
    {
        await using var session = CreateSessionDatabase();
        var service = new CompetencyService(session, new SaveCompetencyValidator(), new SaveBehaviorValidator());

        var seeded = await service.GetAllAsync("pl");
        Assert.Equal(5, seeded.Count);
        Assert.Equal(50, seeded.Sum(x => x.Behaviors.Count));
        Assert.All(seeded, c => Assert.Equal(10, c.Behaviors.Count));
        Assert.Equal(CompetencyType.Soft, seeded.First(x => x.Name == "Wzmacnianie mocnych stron i potencjału").Type);
        Assert.Equal(CompetencyType.Other, seeded.First(x => x.Name == "Odporność psychiczna i podejście oparte na rozwiązaniach").Type);

        var duplicateName = await service.SaveCompetencyAsync(new SaveCompetencyRequest
        {
            Type = CompetencyType.Soft,
            DisplayOrder = 6,
            LanguageCode = "pl",
            Name = "wzmacnianie mocnych stron i potencjału"
        });
        Assert.False(duplicateName.IsSuccess);

        var createdCompetency = await service.SaveCompetencyAsync(new SaveCompetencyRequest
        {
            Type = CompetencyType.Other,
            DisplayOrder = 5,
            LanguageCode = "pl",
            Name = "Zarządzanie czasem",
            Description = "Planowanie i priorytetyzacja zadań."
        });
        Assert.True(createdCompetency.IsSuccess);

        var createdBehavior = await service.SaveBehaviorAsync(new SaveBehaviorRequest
        {
            CompetencyId = createdCompetency.Value.Id,
            DisplayOrder = 1,
            LanguageCode = "pl",
            Description = "Terminowo realizuje powierzone zadania"
        });
        Assert.True(createdBehavior.IsSuccess);

        var duplicateBehavior = await service.SaveBehaviorAsync(new SaveBehaviorRequest
        {
            CompetencyId = createdCompetency.Value.Id,
            DisplayOrder = 2,
            LanguageCode = "pl",
            Description = "terminowo realizuje powierzone zadania"
        });
        Assert.False(duplicateBehavior.IsSuccess);

        var deleteWithBehaviors = await service.DeleteCompetencyAsync(createdCompetency.Value.Id);
        Assert.False(deleteWithBehaviors.IsSuccess);

        var deleteBehavior = await service.DeleteBehaviorAsync(createdCompetency.Value.Id, createdBehavior.Value.Id);
        Assert.True(deleteBehavior.IsSuccess);

        var deleteCompetency = await service.DeleteCompetencyAsync(createdCompetency.Value.Id);
        Assert.True(deleteCompetency.IsSuccess);
    }

    [Fact]
    public async Task RelationServiceSeedsRelationsAndEnforcesFlags()
    {
        await using var session = CreateSessionDatabase();
        var service = new RelationService(session, new SaveRelationValidator());

        var seeded = await service.GetAllAsync("pl");
        Assert.Equal(3, seeded.Count);

        var self = seeded.Single(x => x.IsSelfEsteem);
        Assert.Equal("Samoocena", self.Name);
        Assert.False(self.IsBoss);

        var boss = seeded.Single(x => x.IsBoss);
        Assert.Equal("Zwierzchnik", boss.Name);
        Assert.False(boss.IsSelfEsteem);

        Assert.Contains(seeded, x => x.Name == "Inna relacja" && !x.IsBoss && !x.IsSelfEsteem);

        var bothFlags = await service.SaveAsync(new SaveRelationRequest
        {
            DisplayOrder = 5,
            IsBoss = true,
            IsSelfEsteem = true,
            LanguageCode = "pl",
            Name = "Niespójna"
        });
        Assert.False(bothFlags.IsSuccess);

        var duplicateBoss = await service.SaveAsync(new SaveRelationRequest
        {
            DisplayOrder = 5,
            IsBoss = true,
            IsSelfEsteem = false,
            LanguageCode = "pl",
            Name = "Drugi przełożony"
        });
        Assert.False(duplicateBoss.IsSuccess);

        var duplicateSelf = await service.SaveAsync(new SaveRelationRequest
        {
            DisplayOrder = 5,
            IsBoss = false,
            IsSelfEsteem = true,
            LanguageCode = "pl",
            Name = "Druga samoocena"
        });
        Assert.False(duplicateSelf.IsSuccess);

        var duplicateName = await service.SaveAsync(new SaveRelationRequest
        {
            DisplayOrder = 5,
            LanguageCode = "pl",
            Name = "samoocena"
        });
        Assert.False(duplicateName.IsSuccess);

        var created = await service.SaveAsync(new SaveRelationRequest
        {
            DisplayOrder = 5,
            IsBoss = false,
            IsSelfEsteem = false,
            LanguageCode = "pl",
            Name = "Klient wewnętrzny",
            Description = "Ocena ze strony współpracującego działu."
        });
        Assert.True(created.IsSuccess);
        Assert.Equal(4, (await service.GetAllAsync("pl")).Count);

        var deleted = await service.DeleteAsync(created.Value.Id);
        Assert.True(deleted.IsSuccess);
        Assert.Equal(3, (await service.GetAllAsync("pl")).Count);
    }
}
