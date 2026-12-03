using System.Collections.Concurrent;
using System.Globalization;
using Ebadanie.Data;
using Ebadanie.Features.MindColors;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyReportProgressTests
{
    [Theory]
    [InlineData("pl", "Zapisuję raport i przygotowuję kod QR...")]
    [InlineData("en", "Saving your report and preparing its QR code...")]
    [InlineData("uk", "Зберігаю звіт і готую QR-код...")]
    public async Task SavingReportShowsProgressAndSurfacesFailure(string language, string expectedProgress)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var content = await MindColorsTestContent.Provider.LoadAsync(language);
            var flow = CreateCompletedFlow(language, content);
            var contextFactory = new ControlledReportContextFactory();
            var attempt = contextFactory.EnqueueAttempt();
            var js = new ControlledJsRuntime();
            await using var services = CreateServices(flow, contextFactory, js);
            await using var renderer = new ProgressRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var root = await renderer.Dispatcher.InvokeAsync(renderer.RenderPage);
            var changeEvent = await renderer.Dispatcher.InvokeAsync(() =>
                renderer.FindComponentEvent(root, typeof(RadzenSwitch)));
            var changeArgs = changeEvent.Name == "onchange"
                ? (EventArgs)new ChangeEventArgs { Value = true }
                : new MouseEventArgs();
            var dispatch = renderer.Dispatch(changeEvent.Id, changeArgs);
            await attempt.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var savingText = await renderer.Dispatcher.InvokeAsync(() => renderer.GetText(root));
            Assert.True(renderer.HasAttribute(root, "aria-busy", "true"));
            Assert.DoesNotContain(expectedProgress, savingText);
            Assert.True(renderer.HasAttribute(root, "aria-label", expectedProgress));
            Assert.Single(renderer.GetProgressIndicators(root));
            AssertIndicator(renderer.GetProgressIndicators(root)[0]);

            attempt.Completion.SetException(new InvalidOperationException("Expected test failure."));
            await dispatch.WaitAsync(TimeSpan.FromSeconds(5));

            var failedText = await renderer.Dispatcher.InvokeAsync(() => renderer.GetText(root));
            Assert.Contains(content.PageTexts["SurveyReportSaveError"], failedText);
            Assert.False(renderer.HasAttribute(root, "aria-busy", "true"));
            Assert.Empty(renderer.GetProgressIndicators(root));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    [InlineData("pl", true)]
    public async Task PdfExportShowsProgressAndResetsAfterDownload(string language, bool succeeds = false)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var content = await MindColorsTestContent.Provider.LoadAsync(language);
            var flow = CreateCompletedFlow(language, content);
            var contextFactory = new ControlledReportContextFactory();
            var js = new ControlledJsRuntime();
            await using var services = CreateServices(flow, contextFactory, js);
            await using var renderer = new ProgressRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var root = await renderer.Dispatcher.InvokeAsync(renderer.RenderPage);
            var clickEvent = await renderer.Dispatcher.InvokeAsync(() =>
                renderer.FindButtonEvent(root, "survey-secondary-button", content.PageTexts["SurveyReportDownloadPdf"]));
            var dispatch = renderer.Dispatch(clickEvent, new MouseEventArgs());
            await js.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));

            var exportingText = await renderer.Dispatcher.InvokeAsync(() => renderer.GetText(root));
            Assert.DoesNotContain(content.PageTexts["SurveyReportPdfGenerating"], exportingText);
            Assert.True(renderer.HasAttribute(root, "aria-label", content.PageTexts["SurveyReportPdfGenerating"]));
            Assert.True(renderer.HasAttribute(root, "aria-busy", "true"));
            Assert.Single(renderer.GetProgressIndicators(root));
            AssertIndicator(renderer.GetProgressIndicators(root)[0]);

            if (succeeds)
            {
                js.DownloadCompletion.SetResult();
            }
            else
            {
                js.DownloadCompletion.SetException(new JSException("Expected test failure."));
            }
            await dispatch.WaitAsync(TimeSpan.FromSeconds(10));

            var failedText = await renderer.Dispatcher.InvokeAsync(() => renderer.GetText(root));
            if (succeeds)
            {
                Assert.DoesNotContain(content.PageTexts["SurveyReportPdfExportFailed"], failedText);
            }
            else
            {
                Assert.Contains(content.PageTexts["SurveyReportPdfExportFailed"], failedText);
            }
            Assert.False(renderer.HasAttribute(root, "aria-busy", "true"));
            Assert.Empty(renderer.GetProgressIndicators(root));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private static void AssertIndicator(RadzenProgressBarCircular indicator)
    {
        Assert.Equal(ProgressBarMode.Indeterminate, indicator.Mode);
        Assert.Equal(ProgressBarStyle.Base, indicator.ProgressBarStyle);
        Assert.False(indicator.ShowValue);
    }

    private static SurveyFlowState CreateCompletedFlow(string language, MindColorsPageContent content)
    {
        var flow = new SurveyFlowState();
        flow.StartOrResume(language, content);
        foreach (var row in content.Definition.Rows)
        {
            flow.Session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
            flow.Session.ConfirmRow(row.Id);
        }

        return flow;
    }

    private static ServiceProvider CreateServices(
        SurveyFlowState flow,
        ControlledReportContextFactory contextFactory,
        ControlledJsRuntime js)
    {
        var environment = new TestEnvironment();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EbadanieStorage:EncryptionKey"] = Convert.ToBase64String(Enumerable.Range(0, 32).Select(value => (byte)value).ToArray()),
            ["Database:AutoMigrate"] = "false",
            ["ReportStorage:PublicBaseUrl"] = "https://example.test/"
        }).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton(MindColorsTestContent.Provider)
            .AddSingleton<SurveyReportPdfService>()
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<Radzen.TooltipService>()
            .AddSingleton(flow)
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<TimeProvider>(TimeProvider.System)
            .AddSingleton<IHostEnvironment>(environment)
            .AddSingleton<IWebHostEnvironment>(environment)
            .AddSingleton<NavigationManager, TestNavigationManager>()
            .AddSingleton<IDbContextFactory<ReportStorageContext>>(contextFactory)
            .AddSingleton<ReportStorage>()
            .BuildServiceProvider();
    }

    #pragma warning disable BL0006
    private sealed class ProgressRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public async Task<int> RenderPage()
        {
            var id = AssignRootComponentId(InstantiateComponent(typeof(SurveyReport)));
            await RenderRootComponentAsync(id);
            return id;
        }

        public Task Dispatch(ulong eventHandlerId, EventArgs args) =>
            Dispatcher.InvokeAsync(() => DispatchEventAsync(eventHandlerId, null, args));

        public bool HasAttribute(int componentId, string name, string value) =>
            Frames(componentId).Any(frame =>
                frame.FrameType == RenderTreeFrameType.Attribute &&
                frame.AttributeName == name &&
                string.Equals(frame.AttributeValue is bool boolean
                    ? boolean ? "true" : "false"
                    : Convert.ToString(frame.AttributeValue, CultureInfo.InvariantCulture), value, StringComparison.Ordinal));

        public string GetText(int componentId) =>
            string.Concat(Frames(componentId)
                .Where(frame => frame.FrameType == RenderTreeFrameType.Text)
                .Select(frame => frame.TextContent));

        public RadzenProgressBarCircular[] GetProgressIndicators(int componentId) =>
            Frames(componentId)
                .Where(frame => frame.FrameType == RenderTreeFrameType.Component &&
                    frame.ComponentType == typeof(RadzenProgressBarCircular))
                .Select(frame => (RadzenProgressBarCircular)frame.Component)
                .ToArray();

        public (ulong Id, string Name) FindComponentEvent(int root, Type componentType)
        {
            var component = Frames(root).Single(frame =>
                frame.FrameType == RenderTreeFrameType.Component && frame.ComponentType == componentType);
            var eventFrame = FindEventFrame(component.ComponentId)
                ?? throw new InvalidOperationException($"Could not find a DOM event for '{componentType.Name}'.");
            return (eventFrame.AttributeEventHandlerId, eventFrame.AttributeName);
        }

        public ulong FindButtonEvent(int root, string className, string label)
        {
            var frames = Frames(root);
            for (var index = 0; index < frames.Length; index++)
            {
                var frame = frames[index];
                if (frame.FrameType != RenderTreeFrameType.Element ||
                    !string.Equals(frame.ElementName, "button", StringComparison.Ordinal))
                {
                    continue;
                }

                var subtree = frames.Skip(index + 1).Take(frame.ElementSubtreeLength - 1).ToArray();
                if (!subtree.Any(child =>
                        child.FrameType == RenderTreeFrameType.Attribute &&
                        child.AttributeName == "class" &&
                        Convert.ToString(child.AttributeValue, CultureInfo.InvariantCulture)?.Contains(className, StringComparison.Ordinal) == true) ||
                    !subtree.Any(child =>
                        child.FrameType == RenderTreeFrameType.Text &&
                        child.TextContent.Contains(label, StringComparison.Ordinal)))
                {
                    continue;
                }

                return subtree.Single(child =>
                    child.FrameType == RenderTreeFrameType.Attribute && child.AttributeName == "onclick")
                    .AttributeEventHandlerId;
            }

            throw new InvalidOperationException($"Could not find button '{label}'.");
        }

        private RenderTreeFrame[] Frames(int componentId)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            return frames.Array.Take(frames.Count).ToArray();
        }

        private RenderTreeFrame? FindEventFrame(int componentId)
        {
            foreach (var frame in Frames(componentId))
            {
                if (frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeEventHandlerId != 0)
                {
                    return frame;
                }

                if (frame.FrameType == RenderTreeFrameType.Component && FindEventFrame(frame.ComponentId) is { } nestedEvent)
                {
                    return nestedEvent;
                }
            }

            return null;
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) => throw new InvalidOperationException("Rendering failed.", exception);
    }
    #pragma warning restore BL0006

    private sealed class ControlledReportContextFactory : IDbContextFactory<ReportStorageContext>
    {
        private readonly ConcurrentQueue<Attempt> _attempts = new();

        public Attempt EnqueueAttempt()
        {
            var attempt = new Attempt();
            _attempts.Enqueue(attempt);
            return attempt;
        }

        public ReportStorageContext CreateDbContext() => throw new NotSupportedException();

        public Task<ReportStorageContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            if (!_attempts.TryDequeue(out var attempt))
            {
                throw new InvalidOperationException("No controlled report storage attempt is queued.");
            }

            attempt.Started.TrySetResult();
            return attempt.Completion.Task.WaitAsync(cancellationToken);
        }

        public sealed class Attempt
        {
            public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<ReportStorageContext> Completion { get; } =
                new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    #pragma warning disable BL0016
    private sealed class ControlledJsRuntime : IJSRuntime
    {
        public TaskCompletionSource DownloadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource DownloadCompletion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "mindColorsReport.downloadFileFromStream")
            {
                DownloadStarted.TrySetResult();
                return new ValueTask<TValue>(WaitForDownload<TValue>(cancellationToken));
            }
            #pragma warning restore BL0016

            if (typeof(TValue).Name == "Rect")
            {
                return ValueTask.FromResult((TValue)Activator.CreateInstance(typeof(TValue))!);
            }

            return ValueTask.FromResult(default(TValue)!);
        }

        private async Task<TValue> WaitForDownload<TValue>(CancellationToken cancellationToken)
        {
            await DownloadCompletion.Task.WaitAsync(cancellationToken);
            return default!;
        }
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("https://example.test/", "https://example.test/mindcolors/report");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "ebadanie.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
