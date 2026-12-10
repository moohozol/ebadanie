using Ebadanie.Features.Eval360.Competencies;
using Ebadanie.Features.Eval360.Departments;
using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Features.Eval360.Invitations;
using Ebadanie.Features.Eval360.Languages;
using Ebadanie.Features.Eval360.Participants;
using Ebadanie.Features.Eval360.Portal;
using Ebadanie.Features.Eval360.RatingLevels;
using Ebadanie.Features.Eval360.Relations;
using Ebadanie.Features.Eval360.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniExcelLibs;
using Xunit;

namespace Ebadanie.Tests;

public sealed class Eval360FoundationTests
{
    private static Eval360SessionDatabase CreateSessionDatabase()
    {
        var seedPath = Path.Combine(AppContext.BaseDirectory, "Features", "Eval360", "SeedData");
        var options = Options.Create(new Eval360StorageOptions
        {
            StorageMode = Eval360StorageOptions.SessionInMemoryMode,
            SeedDataPath = seedPath
        });

        return new Eval360SessionDatabase(options, NullLogger<Eval360SessionDatabase>.Instance);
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
    public async Task SeedDataContainsTranslationsForPolishEnglishAndUkrainian()
    {
        await using var session = CreateSessionDatabase();
        var ratingService = new RatingLevelService(session, new SaveRatingLevelValidator());
        var relationService = new RelationService(session, new SaveRelationValidator());
        var competencyService = new CompetencyService(session, new SaveCompetencyValidator(), new SaveBehaviorValidator());

        foreach (var lang in new[] { "pl", "en", "uk" })
        {
            var ratings = await ratingService.GetAllAsync(lang);
            Assert.Equal(7, ratings.Count);
            Assert.All(ratings, r => Assert.Contains(r.Translations, t => t.LanguageCode == lang && !string.IsNullOrWhiteSpace(t.Label)));

            var relations = await relationService.GetAllAsync(lang);
            Assert.Equal(5, relations.Count);
            Assert.All(relations, r => Assert.Contains(r.Translations, t => t.LanguageCode == lang && !string.IsNullOrWhiteSpace(t.Name)));

            var competencies = await competencyService.GetAllAsync(lang);
            Assert.Equal(5, competencies.Count);
            Assert.All(competencies, c =>
            {
                Assert.Contains(c.Translations, t => t.LanguageCode == lang && !string.IsNullOrWhiteSpace(t.Name));
                Assert.Equal(10, c.Behaviors.Count);
                Assert.All(c.Behaviors, b => Assert.Contains(b.Translations, t => t.LanguageCode == lang && !string.IsNullOrWhiteSpace(t.Description)));
            });
        }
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

    [Theory]
    [InlineData("/eval360")]
    [InlineData("/eval360/admin/rating-scales")]
    [InlineData("/eval360/admin/competencies")]
    [InlineData("/eval360/admin/departments")]
    [InlineData("/eval360/admin/relations")]
    [InlineData("/eval360/admin/participants")]
    [InlineData("/eval360/admin/invitations")]
    [InlineData("/eval360/admin/reports")]
    [InlineData("/eval360/surveys")]
    [InlineData("/eval360/surveys/{AccessCode:guid}")]
    [InlineData("/eval360/surveys/{AccessCode:guid}/fill/{AssignmentId:guid}")]
    public void Eval360DemoPagesArePublic(string route)
    {
        var page = Assert.Single(typeof(Eval360SessionDatabase).Assembly.GetTypes(),
            type => type.GetCustomAttributes(typeof(RouteAttribute), false)
                .Cast<RouteAttribute>()
                .Any(attribute => string.Equals(attribute.Template, route, StringComparison.OrdinalIgnoreCase)));
        Assert.True(Attribute.IsDefined(page, typeof(AllowAnonymousAttribute)));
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
        Assert.Equal(5, seeded.Count);

        var self = seeded.Single(x => x.IsSelfEsteem);
        Assert.Equal("Samoocena", self.Name);
        Assert.False(self.IsBoss);

        var boss = seeded.Single(x => x.IsBoss);
        Assert.Equal("Zwierzchnik", boss.Name);
        Assert.False(boss.IsSelfEsteem);

        Assert.Contains(seeded, x => x.Name == "Współpracownik" && !x.IsBoss && !x.IsSelfEsteem);
        Assert.Contains(seeded, x => x.Name == "Podwładny" && !x.IsBoss && !x.IsSelfEsteem);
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
            DisplayOrder = 6,
            IsBoss = false,
            IsSelfEsteem = false,
            LanguageCode = "pl",
            Name = "Klient wewnętrzny",
            Description = "Ocena ze strony współpracującego działu."
        });
        Assert.True(created.IsSuccess);
        Assert.Equal(6, (await service.GetAllAsync("pl")).Count);

        var deleted = await service.DeleteAsync(created.Value.Id);
        Assert.True(deleted.IsSuccess);
        Assert.Equal(5, (await service.GetAllAsync("pl")).Count);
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
        Assert.Equal(15, participants.Sum(x => x.Evaluators.Count));
        Assert.All(participants, p =>
        {
            Assert.Single(p.Evaluators, e => e.IsSelfEsteem);
            Assert.Single(p.Evaluators, e => e.IsBoss);
        });
        var anna = participants.Single(p => p.FullName == "Anna Kowalska");
        Assert.Equal(6, anna.Evaluators.Count);
        Assert.Equal(2, anna.Evaluators.Count(e => e.RelationName == "Współpracownik"));
        Assert.Equal(2, anna.Evaluators.Count(e => e.RelationName == "Podwładny"));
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
        Assert.Equal(18, allAfterValid.Sum(p => p.Evaluators.Count));

        // Re-importing the same file should skip all repeating assignments without failing
        validStream.Position = 0;
        var duplicateImport = await importer.ImportAsync(validStream);
        Assert.True(duplicateImport.IsSuccess);
        Assert.Equal(0, duplicateImport.AddedParticipants);
        Assert.Equal(0, duplicateImport.AddedEvaluators);
        Assert.Equal(3, duplicateImport.SkippedDuplicates);
        Assert.Equal(6, (await participantService.GetAllAsync("pl")).Count);
        Assert.Equal(18, (await participantService.GetAllAsync("pl")).Sum(p => p.Evaluators.Count));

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

    [Fact]
    public async Task InvitationServiceGroupsEvaluatorsAndBuildsSurveyPortal()
    {
        await using var session = CreateSessionDatabase();
        var invitationService = new InvitationService(session);

        var invitations = await invitationService.GetAllAsync();
        // 15 assignments across 11 unique evaluators (Marek Zieliński evaluates all 5 participants)
        Assert.Equal(11, invitations.Count);
        Assert.Equal(15, invitations.Sum(x => x.SurveyCount));

        var marek = invitations.Single(x => x.EvaluatorEmail == "marek.zielinski@firma.pl");
        Assert.Equal(5, marek.SurveyCount);
        Assert.NotEqual(Guid.Empty, marek.AccessCode);

        var marekPortal = await invitationService.GetPortalAsync(marek.AccessCode, "pl");
        Assert.NotNull(marekPortal);
        Assert.Equal(5, marekPortal.Surveys.Count);
        Assert.All(marekPortal.Surveys, s => Assert.Equal(Eval360SurveyStatus.Pending, s.Status));

        var anna = invitations.Single(x => x.EvaluatorEmail == "anna.kowalska@firma.pl");
        Assert.Equal(1, anna.SurveyCount);
        var annaPortal = await invitationService.GetPortalAsync(anna.AccessCode, "pl");
        Assert.NotNull(annaPortal);
        Assert.Single(annaPortal.Surveys);
        Assert.True(annaPortal.Surveys[0].IsSelfEsteem);

        var initialPreview = InvitationService.BuildEmailPreview(marek, "https://ebadanie.com/");
        Assert.DoesNotContain("Przypomnienie", initialPreview.Subject);

        var sent = await invitationService.MarkSentAsync(marek.Id);
        Assert.True(sent.IsSuccess);
        Assert.Equal(1, sent.Value.SentCount);
        Assert.NotNull(sent.Value.LastSentUtc);

        var preview = InvitationService.BuildEmailPreview(sent.Value, "https://ebadanie.com/");
        Assert.Contains(marek.AccessCode.ToString(), preview.PortalUrl);
        Assert.Contains("Przypomnienie", preview.Subject);
    }

    [Fact]
    public async Task MarkAllPendingSentAsyncTargetsOnlyIncompleteEvaluatorsWithEmail()
    {
        await using var session = CreateSessionDatabase();
        var invitationService = new InvitationService(session);
        var surveyService = new EvaluationSurveyService(session);

        var invitations = await invitationService.GetAllAsync();
        var anna = invitations.Single(x => x.EvaluatorEmail == "anna.kowalska@firma.pl");
        var annaPortal = await invitationService.GetPortalAsync(anna.AccessCode, "pl");
        Assert.NotNull(annaPortal);
        var annaSurvey = await surveyService.GetSurveyAsync(anna.AccessCode, annaPortal.Surveys[0].AssignmentId, "pl");
        Assert.NotNull(annaSurvey);

        var ratingId = annaSurvey.RatingOptions.First(r => r.Kind == RatingLevelKind.Standard).Id;
        var fullAnswers = annaSurvey.Competencies
            .SelectMany(c => c.Behaviors)
            .ToDictionary(b => b.Id, _ => ratingId);
        var submitResult = await surveyService.SaveAnswersAsync(anna.AccessCode, annaSurvey.AssignmentId, fullAnswers, submit: true);
        Assert.True(submitResult.IsSuccess);

        var expectedRecipients = (await invitationService.GetAllAsync())
            .Count(x => !string.IsNullOrWhiteSpace(x.EvaluatorEmail) && x.CompletedCount < x.SurveyCount);
        Assert.True(expectedRecipients > 0);

        var sentCount = await invitationService.MarkAllPendingSentAsync();
        Assert.Equal(expectedRecipients, sentCount);

        var updated = await invitationService.GetAllAsync();
        var annaAfter = updated.Single(x => x.Id == anna.Id);
        Assert.Equal(0, annaAfter.SentCount);
        Assert.Null(annaAfter.LastSentUtc);

        Assert.All(
            updated.Where(x => !string.IsNullOrWhiteSpace(x.EvaluatorEmail) && x.CompletedCount < x.SurveyCount),
            x => Assert.Equal(1, x.SentCount));
        Assert.All(
            updated.Where(x => string.IsNullOrWhiteSpace(x.EvaluatorEmail)),
            x => Assert.Equal(0, x.SentCount));
    }

    [Fact]
    public async Task FillAllIncompleteRandomAsyncCompletesAllRemainingSurveys()
    {
        await using var session = CreateSessionDatabase();
        var invitationService = new InvitationService(session);
        var surveyService = new EvaluationSurveyService(session);

        var initialInvitations = await invitationService.GetAllAsync();
        var expectedCount = initialInvitations.Sum(x => x.SurveyCount);
        Assert.True(expectedCount > 0);
        Assert.Equal(0, initialInvitations.Sum(x => x.CompletedCount));

        var filled = await surveyService.FillAllIncompleteRandomAsync();
        Assert.Equal(expectedCount, filled);

        var afterInvitations = await invitationService.GetAllAsync();
        Assert.All(afterInvitations, inv => Assert.Equal(inv.SurveyCount, inv.CompletedCount));

        // Second invocation is a no-op since all surveys are already Completed
        Assert.Equal(0, await surveyService.FillAllIncompleteRandomAsync());
    }

    [Fact]
    public async Task EvaluationSurveyServiceFiltersByDepartmentAndTracksDraftAndCompletion()
    {
        await using var session = CreateSessionDatabase();
        var invitationService = new InvitationService(session);
        var surveyService = new EvaluationSurveyService(session);

        var invitations = await invitationService.GetAllAsync();
        var marek = invitations.Single(x => x.EvaluatorEmail == "marek.zielinski@firma.pl");
        var anna = invitations.Single(x => x.EvaluatorEmail == "anna.kowalska@firma.pl");

        var marekPortal = await invitationService.GetPortalAsync(marek.AccessCode, "pl");
        Assert.NotNull(marekPortal);

        // Anna Kowalska is in Dział Sprzedaży -> 4 competencies (40 behaviors)
        var annaAssignment = marekPortal.Surveys.Single(s => s.AssessedFullName == "Anna Kowalska");
        var annaSurvey = await surveyService.GetSurveyAsync(marek.AccessCode, annaAssignment.AssignmentId, "pl");
        Assert.NotNull(annaSurvey);
        Assert.Equal(4, annaSurvey.Competencies.Count);
        Assert.Equal(40, annaSurvey.Competencies.Sum(c => c.Behaviors.Count));
        Assert.Equal(7, annaSurvey.RatingOptions.Count);

        // Kamil Lewandowski is in Dział IT -> 3 competencies (30 behaviors)
        var kamilAssignment = marekPortal.Surveys.Single(s => s.AssessedFullName == "Kamil Lewandowski");
        var kamilSurvey = await surveyService.GetSurveyAsync(marek.AccessCode, kamilAssignment.AssignmentId, "pl");
        Assert.NotNull(kamilSurvey);
        Assert.Equal(3, kamilSurvey.Competencies.Count);
        Assert.Equal(30, kamilSurvey.Competencies.Sum(c => c.Behaviors.Count));

        // Wrong AccessCode cannot read Marek's assignment
        Assert.Null(await surveyService.GetSurveyAsync(anna.AccessCode, annaAssignment.AssignmentId, "pl"));

        // Save partial draft -> InProgress
        var firstBehaviorId = kamilSurvey.Competencies[0].Behaviors[0].Id;
        var standardRatingId = kamilSurvey.RatingOptions.First(r => r.Kind == RatingLevelKind.Standard).Id;
        var draftResult = await surveyService.SaveAnswersAsync(
            marek.AccessCode,
            kamilAssignment.AssignmentId,
            new Dictionary<Guid, Guid> { [firstBehaviorId] = standardRatingId },
            submit: false);
        Assert.True(draftResult.IsSuccess);
        Assert.Equal(Eval360SurveyStatus.InProgress, draftResult.Value);

        // Submitting incomplete survey fails
        var incompleteSubmit = await surveyService.SaveAnswersAsync(
            marek.AccessCode,
            kamilAssignment.AssignmentId,
            new Dictionary<Guid, Guid> { [firstBehaviorId] = standardRatingId },
            submit: true);
        Assert.False(incompleteSubmit.IsSuccess);

        // Submitting all 30 behaviors with qualitative comments succeeds and marks Completed
        var fullAnswers = kamilSurvey.Competencies
            .SelectMany(c => c.Behaviors)
            .ToDictionary(b => b.Id, _ => standardRatingId);
        var completeSubmit = await surveyService.SaveAnswersAsync(
            marek.AccessCode,
            kamilAssignment.AssignmentId,
            fullAnswers,
            submit: true,
            strengthsComment: "Świetna współpraca i samodzielność techniczna.",
            developmentAreasComment: "Częstsze dzielenie się wiedzą z młodszymi członkami zespołu.");
        Assert.True(completeSubmit.IsSuccess);
        Assert.Equal(Eval360SurveyStatus.Completed, completeSubmit.Value);

        var reloadedKamil = await surveyService.GetSurveyAsync(marek.AccessCode, kamilAssignment.AssignmentId, "pl");
        Assert.NotNull(reloadedKamil);
        Assert.Equal("Świetna współpraca i samodzielność techniczna.", reloadedKamil.StrengthsComment);
        Assert.Equal("Częstsze dzielenie się wiedzą z młodszymi członkami zespołu.", reloadedKamil.DevelopmentAreasComment);

        // Portal reflects 1 completed out of 5
        var updatedPortal = await invitationService.GetPortalAsync(marek.AccessCode, "pl");
        Assert.NotNull(updatedPortal);
        Assert.Equal(1, updatedPortal.Surveys.Count(s => s.Status == Eval360SurveyStatus.Completed));

        // Invitation list reflects CompletedCount and InProgressCount
        var updatedInvitations = await invitationService.GetAllAsync();
        var updatedMarekInvitation = Assert.Single(updatedInvitations, i => i.AccessCode == marek.AccessCode);
        Assert.Equal(1, updatedMarekInvitation.CompletedCount);
        Assert.Equal(0, updatedMarekInvitation.InProgressCount);

        // Resetting completed survey clears answers, comments and restores Pending status
        var resetSucceeded = await surveyService.ResetSurveyAsync(marek.AccessCode, kamilAssignment.AssignmentId);
        Assert.True(resetSucceeded.IsSuccess);

        var resetKamil = await surveyService.GetSurveyAsync(marek.AccessCode, kamilAssignment.AssignmentId, "pl");
        Assert.NotNull(resetKamil);
        Assert.Equal(Eval360SurveyStatus.Pending, resetKamil.Status);
        Assert.Empty(resetKamil.ExistingAnswers);
        Assert.True(string.IsNullOrEmpty(resetKamil.StrengthsComment));
        Assert.True(string.IsNullOrEmpty(resetKamil.DevelopmentAreasComment));

        var invitationsAfterReset = await invitationService.GetAllAsync();
        var marekAfterReset = Assert.Single(invitationsAfterReset, i => i.AccessCode == marek.AccessCode);
        Assert.Equal(0, marekAfterReset.CompletedCount);
        Assert.Equal(0, marekAfterReset.InProgressCount);

        // Paper PDF generation produces a valid PDF document
        var pdfService = new PaperSurveyPdfService();
        var pdfBytes = pdfService.Generate([annaSurvey]);
        Assert.True(pdfBytes.Length > 500);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }

    [Fact]
    public async Task ReportServiceListsSelfAssessmentCandidatesSortedAndAggregatesSingleAndGroupReports()
    {
        await using var session = CreateSessionDatabase();
        var surveyService = new EvaluationSurveyService(session);
        var reportService = new ReportService(session);

        var candidates = await reportService.GetCandidatesAsync();
        Assert.Equal(5, candidates.Count);

        // Sorted by Department ascending, then by last name ascending
        var departments = candidates.Select(c => c.Department).ToList();
        var expectedDepartments = departments
            .OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        Assert.Equal(expectedDepartments, departments);

        // PDF generation also succeeds before any survey is completed (all scores null)
        var emptyReportResult = await reportService.BuildReportAsync([candidates[0].ParticipantId], "pl");
        Assert.True(emptyReportResult.IsSuccess);
        var emptyPdf = new ReportPdfService().Generate(emptyReportResult.Value);
        Assert.True(emptyPdf.Length > 1000);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(emptyPdf, 0, 5));

        // Fill all surveys so we have full numeric and qualitative data
        var filled = await surveyService.FillAllIncompleteRandomAsync();
        Assert.True(filled > 0);

        // Single participant report
        var singleResult = await reportService.BuildReportAsync([candidates[0].ParticipantId], "pl");
        Assert.True(singleResult.IsSuccess);
        Assert.False(singleResult.Value.IsGroupReport);
        Assert.Single(singleResult.Value.SelectedParticipants);
        Assert.NotNull(singleResult.Value.SelfAssessmentAverage);
        Assert.InRange(singleResult.Value.SelfAssessmentAverage!.Value, 3.0, 5.0);
        Assert.NotNull(singleResult.Value.EnvironmentAverage);
        Assert.InRange(singleResult.Value.EnvironmentAverage!.Value, 3.0, 5.0);
        Assert.True(singleResult.Value.SelfAssessmentAnswersCount > 0);
        Assert.True(singleResult.Value.EnvironmentAnswersCount > 0);
        Assert.Equal(
            singleResult.Value.StandardAnswersCount,
            singleResult.Value.SelfAssessmentAnswersCount + singleResult.Value.EnvironmentAnswersCount);
        Assert.All(singleResult.Value.Competencies, c =>
        {
            Assert.NotNull(c.SelfAssessmentAverage);
            Assert.NotNull(c.EnvironmentAverage);
        });
        Assert.NotEmpty(singleResult.Value.Competencies);
        Assert.NotEmpty(singleResult.Value.QualitativeEntries);

        // Group report across all 5 participants
        var groupResult = await reportService.BuildReportAsync(candidates.Select(c => c.ParticipantId).ToList(), "pl");
        Assert.True(groupResult.IsSuccess);
        Assert.True(groupResult.Value.IsGroupReport);
        Assert.Equal(5, groupResult.Value.SelectedParticipants.Count);
        Assert.Equal(groupResult.Value.TotalSurveysCount, groupResult.Value.CompletedSurveysCount);
        Assert.NotNull(groupResult.Value.SelfAssessmentAverage);
        Assert.InRange(groupResult.Value.SelfAssessmentAverage!.Value, 3.0, 5.0);
        Assert.NotNull(groupResult.Value.EnvironmentAverage);
        Assert.InRange(groupResult.Value.EnvironmentAverage!.Value, 3.0, 5.0);
        Assert.Equal(
            groupResult.Value.StandardAnswersCount,
            groupResult.Value.SelfAssessmentAnswersCount + groupResult.Value.EnvironmentAnswersCount);
        Assert.Equal(5, groupResult.Value.Competencies.Count);

        // PDF generation for individual and group reports produces valid PDF documents
        var reportPdfService = new ReportPdfService();
        var singlePdf = reportPdfService.Generate(singleResult.Value);
        Assert.True(singlePdf.Length > 1000);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(singlePdf, 0, 5));

        var groupPdf = reportPdfService.Generate(groupResult.Value);
        Assert.True(groupPdf.Length > 1000);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(groupPdf, 0, 5));
    }

    [Fact]
    public async Task ReportServiceExcludesRefusalAndUnableToObserveFromAllAverages()
    {
        await using var session = CreateSessionDatabase();
        var invitationService = new InvitationService(session);
        var surveyService = new EvaluationSurveyService(session);
        var reportService = new ReportService(session);

        var candidates = await reportService.GetCandidatesAsync();
        var target = candidates.First(c => c.FullName == "Kamil Lewandowski");

        // Self-assessment: all behaviors rated 4, except 1 Refusal (0) and 1 UnableToObserve (6)
        var invitations = await invitationService.GetAllAsync();
        var kamilInv = invitations.Single(i => i.EvaluatorName == "Kamil Lewandowski");
        var kamilPortal = await invitationService.GetPortalAsync(kamilInv.AccessCode, "pl");
        Assert.NotNull(kamilPortal);
        var selfItem = kamilPortal.Surveys.Single(s => s.AssessedFullName == "Kamil Lewandowski" && s.IsSelfEsteem);
        var selfSurvey = await surveyService.GetSurveyAsync(kamilInv.AccessCode, selfItem.AssignmentId, "pl");
        Assert.NotNull(selfSurvey);

        var refusalId = selfSurvey.RatingOptions.Single(r => r.Kind == RatingLevelKind.Refusal).Id;
        var unableId = selfSurvey.RatingOptions.Single(r => r.Kind == RatingLevelKind.UnableToObserve).Id;
        var rating4Id = selfSurvey.RatingOptions.Single(r => r.Kind == RatingLevelKind.Standard && r.Value == 4).Id;

        var selfBehaviors = selfSurvey.Competencies.SelectMany(c => c.Behaviors).ToList();
        var selfAnswers = new Dictionary<Guid, Guid>();
        for (var i = 0; i < selfBehaviors.Count; i++)
        {
            selfAnswers[selfBehaviors[i].Id] = i == 0 ? refusalId : i == 1 ? unableId : rating4Id;
        }
        var selfSave = await surveyService.SaveAnswersAsync(kamilInv.AccessCode, selfItem.AssignmentId, selfAnswers, submit: true);
        Assert.True(selfSave.IsSuccess);

        // Manager assessment (Marek Zieliński): all behaviors rated 2, except 1 Refusal (0)
        var marekInv = invitations.Single(i => i.EvaluatorName == "Marek Zieliński");
        var marekPortal = await invitationService.GetPortalAsync(marekInv.AccessCode, "pl");
        Assert.NotNull(marekPortal);
        var mgrItem = marekPortal.Surveys.Single(s => s.AssessedFullName == "Kamil Lewandowski");
        var mgrSurvey = await surveyService.GetSurveyAsync(marekInv.AccessCode, mgrItem.AssignmentId, "pl");
        Assert.NotNull(mgrSurvey);

        var rating2Id = mgrSurvey.RatingOptions.Single(r => r.Kind == RatingLevelKind.Standard && r.Value == 2).Id;
        var mgrBehaviors = mgrSurvey.Competencies.SelectMany(c => c.Behaviors).ToList();
        var mgrAnswers = new Dictionary<Guid, Guid>();
        for (var i = 0; i < mgrBehaviors.Count; i++)
        {
            mgrAnswers[mgrBehaviors[i].Id] = i == 0 ? refusalId : rating2Id;
        }
        var mgrSave = await surveyService.SaveAnswersAsync(marekInv.AccessCode, mgrItem.AssignmentId, mgrAnswers, submit: true);
        Assert.True(mgrSave.IsSuccess);

        var reportResult = await reportService.BuildReportAsync([target.ParticipantId], "pl");
        Assert.True(reportResult.IsSuccess);
        var report = reportResult.Value;

        // Average MUST be exact 4.00 for self (ignoring 0 & 6) and exact 2.00 for environment (ignoring 0)
        Assert.Equal(4.00, report.SelfAssessmentAverage);
        Assert.Equal(2.00, report.EnvironmentAverage);
        Assert.Equal(2, report.RefusalCount);
        Assert.Equal(1, report.UnableToObserveCount);
        Assert.Equal(selfBehaviors.Count - 2, report.SelfAssessmentAnswersCount);
        Assert.Equal(mgrBehaviors.Count - 1, report.EnvironmentAnswersCount);
    }
}
