using Ebadanie.Features.Eval180.Competencies;
using Ebadanie.Features.Eval180.Departments;
using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Features.Eval180.Participants;
using Ebadanie.Features.Eval180.RatingLevels;
using Ebadanie.Features.Eval180.Relations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniExcelLibs;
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

        var departments = await service.GetDepartmentsAsync();
        Assert.Equal(5, departments.Count);

        var seeded = await service.GetAllAsync("pl");
        Assert.Equal(5, seeded.Count);
        Assert.Equal(50, seeded.Sum(x => x.Behaviors.Count));
        Assert.All(seeded, c => Assert.Equal(10, c.Behaviors.Count));
        Assert.Equal(5, seeded.First(x => x.Name == "Wzmacnianie mocnych stron i potencjału").Departments.Count);
        Assert.Equal(3, seeded.First(x => x.Name == "Odporność psychiczna i podejście oparte na rozwiązaniach").Departments.Count);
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
            DisplayOrder = 6,
            LanguageCode = "pl",
            Name = "Zarządzanie czasem",
            Description = "Planowanie i priorytetyzacja zadań.",
            DepartmentIds = [departments[0].Id, departments[1].Id]
        });
        Assert.True(createdCompetency.IsSuccess);
        Assert.Equal(2, createdCompetency.Value.Departments.Count);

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

    [Fact]
    public async Task ParticipantServiceSeedsFiveSubjectsWithElevenEvaluatorsAndEnforcesRules()
    {
        await using var session = CreateSessionDatabase();
        var relationService = new RelationService(session, new SaveRelationValidator());
        var participantService = new ParticipantService(
            session,
            new SaveAssessedParticipantValidator(),
            new SaveParticipantEvaluatorValidator());

        var participants = await participantService.GetAllAsync("pl");
        Assert.Equal(5, participants.Count);
        Assert.Equal(11, participants.Sum(x => x.Evaluators.Count));
        Assert.All(participants, p =>
        {
            Assert.Single(p.Evaluators, e => e.IsSelfEsteem);
            Assert.Single(p.Evaluators, e => e.IsBoss);
        });
        Assert.Single(participants, p => p.Evaluators.Count == 3 && p.Evaluators.Any(e => !e.IsSelfEsteem && !e.IsBoss));

        var relations = await relationService.GetAllAsync("pl");
        var bossRelation = relations.Single(r => r.IsBoss);
        Assert.False((await relationService.DeleteAsync(bossRelation.Id)).IsSuccess);

        var created = await participantService.SaveParticipantAsync(new SaveAssessedParticipantRequest
        {
            DisplayOrder = 6,
            FullName = "Jan Testowy",
            Email = "jan.testowy@firma.pl",
            Department = "Dział Testowy",
            Position = "Tester"
        });
        Assert.True(created.IsSuccess);

        var selfRelation = relations.Single(r => r.IsSelfEsteem);
        var addSelf = await participantService.SaveEvaluatorAsync(new SaveParticipantEvaluatorRequest
        {
            AssessedParticipantId = created.Value.Id,
            RelationId = selfRelation.Id,
            DisplayOrder = 1,
            EvaluatorName = "Jan Testowy",
            EvaluatorEmail = "jan.testowy@firma.pl"
        });
        Assert.True(addSelf.IsSuccess);

        var duplicateSelf = await participantService.SaveEvaluatorAsync(new SaveParticipantEvaluatorRequest
        {
            AssessedParticipantId = created.Value.Id,
            RelationId = selfRelation.Id,
            DisplayOrder = 2,
            EvaluatorName = "Inny Jan",
            EvaluatorEmail = "inny.jan@firma.pl"
        });
        Assert.False(duplicateSelf.IsSuccess);

        Assert.False((await participantService.DeleteParticipantAsync(created.Value.Id)).IsSuccess);
        Assert.True((await participantService.DeleteEvaluatorAsync(created.Value.Id, addSelf.Value.Id)).IsSuccess);
        Assert.True((await participantService.DeleteParticipantAsync(created.Value.Id)).IsSuccess);
    }

    [Fact]
    public void ParticipantExcelTemplateContainsThreeExampleRows()
    {
        var bytes = ParticipantExcelTemplate.BuildTemplateBytes();
        Assert.NotEmpty(bytes);

        using var stream = new MemoryStream(bytes);
        var rows = stream.Query<ParticipantTemplateRow>(sheetName: ParticipantExcelTemplate.SheetName).ToList();

        Assert.Equal(3, rows.Count);
        Assert.Equal("Samoocena", rows[0].RelationName);
        Assert.Equal("Zwierzchnik", rows[1].RelationName);
        Assert.Equal("Inna relacja", rows[2].RelationName);
        Assert.All(rows, row =>
        {
            Assert.False(string.IsNullOrWhiteSpace(row.AssessedFullName));
            Assert.False(string.IsNullOrWhiteSpace(row.AssessedEmail));
            Assert.False(string.IsNullOrWhiteSpace(row.EvaluatorName));
            Assert.False(string.IsNullOrWhiteSpace(row.EvaluatorEmail));
        });
    }

    [Fact]
    public async Task ParticipantExcelImporterImportsValidTemplateAndRejectsInvalidRows()
    {
        await using var session = CreateSessionDatabase();
        var importer = new ParticipantExcelImporter(session);
        var participantService = new ParticipantService(
            session,
            new SaveAssessedParticipantValidator(),
            new SaveParticipantEvaluatorValidator());

        using var validStream = new MemoryStream(ParticipantExcelTemplate.BuildTemplateBytes());
        var validResult = await importer.ImportAsync(validStream);

        Assert.True(validResult.IsSuccess);
        Assert.Equal(1, validResult.AddedParticipants);
        Assert.Equal(3, validResult.AddedEvaluators);
        Assert.Empty(validResult.Errors);

        var allAfterValid = await participantService.GetAllAsync("pl");
        Assert.Equal(6, allAfterValid.Count);
        Assert.Equal(14, allAfterValid.Sum(p => p.Evaluators.Count));

        // Re-importing the same file should skip all repeating assignments without failing
        validStream.Position = 0;
        var duplicateImport = await importer.ImportAsync(validStream);
        Assert.True(duplicateImport.IsSuccess);
        Assert.Equal(0, duplicateImport.AddedParticipants);
        Assert.Equal(0, duplicateImport.AddedEvaluators);
        Assert.Equal(3, duplicateImport.SkippedDuplicates);
        Assert.Equal(6, (await participantService.GetAllAsync("pl")).Count);
        Assert.Equal(14, (await participantService.GetAllAsync("pl")).Sum(p => p.Evaluators.Count));

        // Invalid rows: bad email, unknown relation, duplicate self-esteem
        using var invalidStream = new MemoryStream();
        invalidStream.SaveAs(new Dictionary<string, object>
        {
            [ParticipantExcelTemplate.SheetName] = new List<ParticipantTemplateRow>
            {
                new()
                {
                    AssessedFullName = "Ewa Test",
                    AssessedEmail = "not-an-email",
                    RelationName = "Nieznana",
                    EvaluatorName = "Ewa Test",
                    EvaluatorEmail = "bad-email"
                }
            }
        });
        invalidStream.Position = 0;
        var invalidResult = await importer.ImportAsync(invalidStream);

        Assert.False(invalidResult.IsSuccess);
        Assert.Contains(invalidResult.Errors, e => e.Contains("Wiersz 2") && e.Contains("E-mail osoby ocenianej"));
        Assert.Contains(invalidResult.Errors, e => e.Contains("Wiersz 2") && e.Contains("nieznana relacja"));
        Assert.Equal(6, (await participantService.GetAllAsync("pl")).Count);

        // Paper-only participants without email should be accepted and deduplicated on re-import
        using var paperStream = new MemoryStream();
        paperStream.SaveAs(new Dictionary<string, object>
        {
            [ParticipantExcelTemplate.SheetName] = new List<ParticipantTemplateRow>
            {
                new()
                {
                    AssessedFullName = "Marek Papierowy",
                    AssessedEmail = "",
                    Department = "Produkcja",
                    Position = "Operator",
                    RelationName = "Samoocena",
                    EvaluatorName = "Marek Papierowy",
                    EvaluatorEmail = ""
                },
                new()
                {
                    AssessedFullName = "Marek Papierowy",
                    AssessedEmail = "",
                    Department = "Produkcja",
                    Position = "Operator",
                    RelationName = "Zwierzchnik",
                    EvaluatorName = "Kierownik Zmiany",
                    EvaluatorEmail = ""
                }
            }
        });
        paperStream.Position = 0;
        var paperResult = await importer.ImportAsync(paperStream);
        Assert.True(paperResult.IsSuccess);
        Assert.Equal(1, paperResult.AddedParticipants);
        Assert.Equal(2, paperResult.AddedEvaluators);

        paperStream.Position = 0;
        var paperReimport = await importer.ImportAsync(paperStream);
        Assert.True(paperReimport.IsSuccess);
        Assert.Equal(0, paperReimport.AddedParticipants);
        Assert.Equal(0, paperReimport.AddedEvaluators);
        Assert.Equal(2, paperReimport.SkippedDuplicates);
    }

    [Fact]
    public async Task DepartmentServiceManagesCrudAndProtectsAssignedDepartments()
    {
        await using var session = CreateSessionDatabase();
        var service = new DepartmentService(session, new SaveDepartmentValidator());

        var seeded = await service.GetAllAsync();
        Assert.Equal(5, seeded.Count);

        var assignedDepartment = seeded.First(d => d.CompetencyCount > 0);
        Assert.False((await service.DeleteAsync(assignedDepartment.Id)).IsSuccess);

        var duplicateName = await service.SaveAsync(new SaveDepartmentRequest
        {
            DisplayOrder = 6,
            Name = "dział it"
        });
        Assert.False(duplicateName.IsSuccess);

        var created = await service.SaveAsync(new SaveDepartmentRequest
        {
            DisplayOrder = 6,
            Name = "Dział Logistyki"
        });
        Assert.True(created.IsSuccess);
        Assert.Equal(6, (await service.GetAllAsync()).Count);

        var updated = await service.SaveAsync(new SaveDepartmentRequest
        {
            Id = created.Value.Id,
            DisplayOrder = 6,
            Name = "Dział Logistyki i Magazynu"
        });
        Assert.True(updated.IsSuccess);
        Assert.Equal("Dział Logistyki i Magazynu", updated.Value.Name);

        var deleted = await service.DeleteAsync(created.Value.Id);
        Assert.True(deleted.IsSuccess);
        Assert.Equal(5, (await service.GetAllAsync()).Count);
    }
}
