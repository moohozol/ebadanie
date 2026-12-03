using System.Globalization;
using Ebadanie.Features.MindColors;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Radzen.Blazor;
using Xunit;

namespace Ebadanie.Tests;

public sealed class ReportAccessInteractionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothFormsRestoreSavedReportsFromCodesAndLinks(bool dedicatedPage)
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var options = new DbContextOptionsBuilder<ReportStorageContext>()
            .UseSqlServer(database.ConnectionString).Options;
        var factory = new TestContextFactory(options);
        await using (var context = factory.CreateDbContext())
            await context.Database.MigrateAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EbadanieStorage:EncryptionKey"] = Convert.ToBase64String(new byte[32]),
            ["ReportStorage:PublicBaseUrl"] = "https://example.test/"
        }).Build();
        var content = await MindColorsTestContent.Provider.LoadAsync("en");
        var original = new SurveyFlowState();
        original.StartOrResume("en", content);
        foreach (var row in content.Definition.Rows)
        {
            original.Session.SetRanking(row.Id, row.Traits.Select(trait => trait.Id).ToArray());
            original.Session.ConfirmRow(row.Id);
        }
        var snapshot = SurveyReportSnapshot.Create(original);
        var storage = new ReportStorage(factory, config, TimeProvider.System, new TestEnvironment());
        var code = await storage.SaveAsync(snapshot);

        var inputs = new List<string> { "https://evil.test/mindcolors/report#report=" + code, "invalid", code,
            "https://example.test/mindcolors/report#report=" + code };
        if (!dedicatedPage)
            inputs.Add("direct-fragment");
        foreach (var input in inputs)
        {
            var direct = input == "direct-fragment";
            var flow = new SurveyFlowState();
            var navigation = new TestNavigationManager();
            await using var services = new ServiceCollection()
                .AddLogging().AddLocalization().AddOptions()
                .AddSingleton(MindColorsTestContent.Provider)
                .AddSingleton<SurveyReportPdfService>()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager>(navigation)
                .AddSingleton<IConfiguration>(config)
                .AddSingleton<IJSRuntime>(new TestJSRuntime(direct ? code : null))
                .AddSingleton<Radzen.TooltipService>()
                .AddSingleton(flow)
                .AddSingleton(storage)
                .BuildServiceProvider();
            await using var renderer = new EventRenderer(services, services.GetRequiredService<ILoggerFactory>());
            await renderer.Dispatcher.InvokeAsync(async () =>
            {
                var previousCulture = CultureInfo.CurrentUICulture;
                try
                {
                    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
                    var root = await renderer.RenderPage(dedicatedPage ? typeof(SurveyReportOpen) : typeof(SurveyReport));
                    if (!direct)
                        await renderer.Submit(root, input);
                    else
                        for (var attempt = 0; attempt < 100 && !renderer.HasAttribute(root, "class", "survey-results"); attempt++)
                            await Task.Delay(50);
                    var accepted = direct || input == code || input.StartsWith("https://example.test/", StringComparison.Ordinal);
                    if (!accepted)
                        Assert.True(renderer.HasAttribute(root, "role", "alert"));
                    else if (!dedicatedPage)
                        Assert.True(renderer.HasAttribute(root, "class", "survey-results"));
                }
                finally
                {
                    CultureInfo.CurrentUICulture = previousCulture;
                }
            });
            var valid = direct || input == code || input.StartsWith("https://example.test/", StringComparison.Ordinal);
            if (dedicatedPage && valid)
            {
                Assert.NotNull(flow.SavedReport);
                Assert.Equal(code, flow.ReportAccessCode);
                Assert.Equal("/mindcolors/report", navigation.LastUri);
            }
            else if (!valid)
            {
                Assert.Null(flow.SavedReport);
                Assert.Null(navigation.LastUri);
            }
        }
    }

#pragma warning disable BL0006
    private sealed class EventRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public async Task<int> RenderPage(Type type)
        {
            var id = AssignRootComponentId(InstantiateComponent(type));
            await RenderRootComponentAsync(id);
            return id;
        }

        public async Task Submit(int root, string input)
        {
            var frames = GetCurrentRenderTreeFrames(root);
            var inputFrame = frames.Array.Take(frames.Count)
                .Single(frame => frame.FrameType == RenderTreeFrameType.Component && frame.ComponentType == typeof(RadzenTextBox));
            var inputFrames = GetCurrentRenderTreeFrames(inputFrame.ComponentId);
            var change = inputFrames.Array.Take(inputFrames.Count)
                .Single(frame => frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "onchange")
                .AttributeEventHandlerId;
            var submit = frames.Array.Take(frames.Count)
                .Single(frame => frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "onsubmit")
                .AttributeEventHandlerId;
            await DispatchEventAsync(change, null, new ChangeEventArgs { Value = input });
            await DispatchEventAsync(submit, null, new EventArgs());
        }

        public bool HasAttribute(int root, string name, string value)
        {
            var frames = GetCurrentRenderTreeFrames(root);
            return frames.Array.Take(frames.Count).Any(frame =>
                frame.FrameType == RenderTreeFrameType.Attribute &&
                frame.AttributeName == name && Equals(frame.AttributeValue, value));
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) => throw new InvalidOperationException("Rendering failed.", exception);
    }
#pragma warning restore BL0006

    private sealed class TestContextFactory(DbContextOptions<ReportStorageContext> options) : IDbContextFactory<ReportStorageContext>
    {
        public ReportStorageContext CreateDbContext() => new(options);
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("https://example.test/", "https://example.test/mindcolors/report/open");
        public string? LastUri { get; private set; }
        protected override void NavigateToCore(string uri, bool forceLoad) => LastUri = uri;
        protected override void NavigateToCore(string uri, NavigationOptions options) => LastUri = uri;
    }

#pragma warning disable BL0016
    private sealed class TestJSRuntime(string? directCode) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            Result<TValue>(identifier);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            Result<TValue>(identifier);
        private ValueTask<TValue> Result<TValue>(string identifier) =>
            ValueTask.FromResult(identifier == "mindColorsReport.takeCode"
                ? (TValue)(object?)directCode!
                : typeof(TValue).Name == "Rect" ? (TValue)Activator.CreateInstance(typeof(TValue))! : default!);
    }
#pragma warning restore BL0016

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
