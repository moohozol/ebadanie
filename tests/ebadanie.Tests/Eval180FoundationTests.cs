using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Features.Eval180.RatingLevels;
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

        var langServiceA = new LanguageService(sessionA, new SaveLanguageValidator());
        var langServiceB = new LanguageService(sessionB, new SaveLanguageValidator());

        var initialA = await langServiceA.GetAllAsync();
        Assert.Equal(3, initialA.Count);
        Assert.Contains(initialA, x => x.Code == "pl" && x.IsDefault);

        var addResult = await langServiceA.SaveAsync(new SaveLanguageRequest
        {
            Code = "de",
            Name = "Deutsch",
            DisplayOrder = 4,
            IsDefault = false
        });
        Assert.True(addResult.IsSuccess);

        var afterAddA = await langServiceA.GetAllAsync();
        var afterAddB = await langServiceB.GetAllAsync();

        Assert.Equal(4, afterAddA.Count);
        Assert.Equal(3, afterAddB.Count);
        Assert.DoesNotContain(afterAddB, x => x.Code == "de");
    }

    [Fact]
    public async Task ResetDemoRestoresInitialSeedData()
    {
        await using var session = CreateSessionDatabase();
        var langService = new LanguageService(session, new SaveLanguageValidator());

        await langService.SaveAsync(new SaveLanguageRequest
        {
            Code = "fr",
            Name = "Français",
            DisplayOrder = 4
        });
        Assert.Equal(4, (await langService.GetAllAsync()).Count);

        await session.ResetDemoAsync();

        var afterReset = await langService.GetAllAsync();
        Assert.Equal(3, afterReset.Count);
        Assert.DoesNotContain(afterReset, x => x.Code == "fr");
    }

    [Fact]
    public async Task CannotDeleteDefaultLanguage()
    {
        await using var session = CreateSessionDatabase();
        var langService = new LanguageService(session, new SaveLanguageValidator());

        var deleteDefault = await langService.DeleteAsync("pl");
        Assert.False(deleteDefault.IsSuccess);

        var deleteNonDefault = await langService.DeleteAsync("en");
        Assert.True(deleteNonDefault.IsSuccess);
        Assert.Equal(2, (await langService.GetAllAsync()).Count);
    }

    [Fact]
    public async Task RatingLevelServiceSeedsAndManagesScaleLevels()
    {
        await using var session = CreateSessionDatabase();
        var ratingService = new RatingLevelService(session, new SaveRatingLevelValidator());

        var seeded = await ratingService.GetAllAsync("pl");
        Assert.Equal(5, seeded.Count);
        Assert.Equal("Spełnia oczekiwania", seeded.First(x => x.Value == 3).Label);

        var duplicateResult = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 3,
            DisplayOrder = 6,
            LanguageCode = "pl",
            Label = "Duplikat"
        });
        Assert.False(duplicateResult.IsSuccess);

        var createResult = await ratingService.SaveAsync(new SaveRatingLevelRequest
        {
            Value = 6,
            DisplayOrder = 6,
            LanguageCode = "pl",
            Label = "Wybitny",
            Description = "Przykładowy szósty poziom."
        });
        Assert.True(createResult.IsSuccess);
        Assert.Equal(6, (await ratingService.GetAllAsync("pl")).Count);

        var deleteResult = await ratingService.DeleteAsync(createResult.Value.Id);
        Assert.True(deleteResult.IsSuccess);
        Assert.Equal(5, (await ratingService.GetAllAsync("pl")).Count);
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
        Assert.Matches(@"(?s)<AuthorizeView>\s*<Authorized>.*?SidebarEval180.*?</Authorized>\s*</AuthorizeView>", layout);
    }
}
