#nullable enable

using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace Ebadanie.Features.InterpersonalCommunication;

public sealed class CommunicationContentProvider
{
    private readonly string _dataDirectory;
    private readonly Dictionary<string, Lazy<Task<CommunicationContent>>> _contents = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public CommunicationContentProvider(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _dataDirectory = Path.GetFullPath(dataDirectory);
    }

    public Task<CommunicationContent> LoadAsync(
        string cultureName,
        CancellationToken cancellationToken = default)
    {
        var language = CultureInfo.GetCultureInfo(cultureName).TwoLetterISOLanguageName;
        Lazy<Task<CommunicationContent>> lazyContent;
        lock (_gate)
        {
            if (!_contents.TryGetValue(language, out lazyContent!))
            {
                lazyContent = new Lazy<Task<CommunicationContent>>(
                    () => LoadFileAsync(language),
                    LazyThreadSafetyMode.ExecutionAndPublication);
                _contents.Add(language, lazyContent);
            }
        }

        return lazyContent.Value.WaitAsync(cancellationToken);
    }

    private async Task<CommunicationContent> LoadFileAsync(string language)
    {
        var path = Path.Combine(_dataDirectory, $"communication.{language}.json");
        await using var stream = File.OpenRead(path);
        var content = await JsonSerializer.DeserializeAsync<CommunicationContent>(
            stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (content is null ||
            !string.Equals(content.Language, language, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Communication JSON file '{path}' contains '{content?.Language}' content, not '{language}'.");
        }

        CommunicationContentValidator.Validate(content, path);
        return content;
    }
}

public abstract class CommunicationPageBase : ComponentBase
{
    [Inject]
    protected CommunicationContentProvider ContentProvider { get; set; } = null!;

    protected CommunicationContent Content { get; private set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        Content = await ContentProvider.LoadAsync(CultureInfo.CurrentUICulture.Name);
    }
}

public sealed record CommunicationContent(
    string Language,
    CommunicationSharedContent Shared,
    CommunicationLandingContent Landing,
    CommunicationGoalsContent Goals,
    CommunicationProgramContent Program,
    CommunicationHandbookContent Handbook,
    CommunicationExercisesContent Exercises,
    CommunicationPurchaseContent Purchase,
    CommunicationPricingContent Pricing);

public sealed record CommunicationSharedContent(
    string Eyebrow,
    string GoalLabel,
    string TimeLabel,
    string InstructionsLabel,
    string DebriefLabel,
    string AdaptationLabel);

public sealed record CommunicationCard(string Title, string Text, string Link);

public sealed record CommunicationLandingContent(
    string Title,
    string Lead,
    string ImageAlt,
    string IntroHeading,
    string IntroText,
    string MaterialsIntro,
    string MaterialsHeading,
    IReadOnlyList<CommunicationCard> Cards);

public sealed record CommunicationGoalsContent(
    string Title,
    string Lead,
    string ImageAlt,
    string AudienceHeading,
    string AudienceText,
    string ResultsHeading,
    IReadOnlyList<CommunicationCard> Results,
    string ResponsibleHeading,
    string ResponsibleText,
    string SafetyLabel,
    string SafetyText,
    string TransferHeading,
    string TransferText);

public sealed record CommunicationProgramEntry(string Time, string Title, string Text);

public sealed record CommunicationProgramContent(
    string Title,
    string Lead,
    string ImageAlt,
    string TimelineHeading,
    IReadOnlyList<CommunicationProgramEntry> Timeline,
    string PrinciplesHeading,
    IReadOnlyList<string> Principles);

public sealed record CommunicationHandbookBlock(string Type, string Text);

public sealed record CommunicationHandbookContent(
    string Title,
    string Lead,
    string ImageAlt,
    IReadOnlyList<CommunicationHandbookBlock> Blocks);

public sealed record CommunicationExerciseContent(
    string Id,
    string Title,
    string Goal,
    string Duration,
    IReadOnlyList<string> Instructions,
    IReadOnlyList<string> DebriefQuestions,
    string Adaptation,
    string ThumbnailAlt);

public sealed record CommunicationSafetyContent(
    string Heading,
    string Text,
    string ThumbnailAlt);

public sealed record CommunicationExercisesContent(
    string Title,
    string Lead,
    string ImageAlt,
    CommunicationSafetyContent Safety,
    string ProgramHeading,
    string BankHeading,
    IReadOnlyList<CommunicationExerciseContent> ProgramExercises,
    IReadOnlyList<CommunicationExerciseContent> AdditionalExercises);

public sealed record CommunicationPriceContent(
    string Prefix,
    string Highlight,
    string Suffix);

public sealed record CommunicationPurchaseContent(
    string Title,
    string Lead,
    string ImageAlt,
    string MaterialsHeading,
    string MaterialsText,
    string PricingHeading,
    string PricingText,
    string PricingLink);

public sealed record CommunicationPricingContent(
    string Title,
    string Lead,
    string ImageAlt,
    string IconAlt,
    string MaterialsHeading,
    string MaterialsStatement,
    string WorkshopHeading,
    string WorkshopText,
    CommunicationPriceContent WorkshopPrice,
    string WorkshopDetails,
    string FeedbackHeading,
    string FeedbackText,
    string FeedbackPrice,
    string SharedTermsHeading,
    IReadOnlyList<string> SharedTerms,
    string ContactHeading,
    string ContactText,
    string ContactLink);

internal static class CommunicationContentValidator
{
    public static void Validate(CommunicationContent content, string path)
    {
        var expectedExerciseIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "by-touch",
            "rumor",
            "four-languages",
            "locker-room",
            "preferences",
            "four-questions",
            "channel-map",
            "paraphrase",
            "role"
        };
        var exercises = content.Exercises.ProgramExercises
            .Concat(content.Exercises.AdditionalExercises)
            .ToArray();
        if (!expectedExerciseIds.SetEquals(exercises.Select(exercise => exercise.Id)) ||
            exercises.Any(exercise =>
                string.IsNullOrWhiteSpace(exercise.Title) ||
                string.IsNullOrWhiteSpace(exercise.Goal) ||
                string.IsNullOrWhiteSpace(exercise.Duration) ||
                exercise.Instructions.Count == 0 ||
                exercise.DebriefQuestions.Count == 0 ||
                string.IsNullOrWhiteSpace(exercise.Adaptation) ||
                string.IsNullOrWhiteSpace(exercise.ThumbnailAlt)))
        {
            throw new InvalidDataException(
                $"Communication JSON file '{path}' has invalid exercise content.");
        }

        if (content.Landing.Cards.Count != 6 ||
            content.Goals.Results.Count != 6 ||
            content.Program.Timeline.Count != 10 ||
            content.Handbook.Blocks.Count == 0 ||
            content.Pricing.SharedTerms.Count == 0)
        {
            throw new InvalidDataException(
                $"Communication JSON file '{path}' has incomplete page content.");
        }
    }
}
