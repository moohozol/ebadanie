using System.Globalization;
using System.Net;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Ebadanie.Features.MindColors;
using Xunit;

namespace Ebadanie.Tests;

public sealed class SurveyIntroductionPageTests
{
    private static MindColorsPageContentProvider ContentProvider => MindColorsTestContent.Provider;
    private static readonly IConfiguration AuthConfiguration = new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["AzureAd:TenantId"] = "11111111-1111-1111-1111-111111111111",
            ["AzureAd:ClientId"] = "22222222-2222-2222-2222-222222222222",
            ["AzureAd:ClientSecret"] = "test-secret"
        }).Build();

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("uk")]
    public async Task IntroductionRendersAllLocalizedPortraitsAndQuestionnaireLink(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.CurrentUICulture = culture;
            var definition = await ContentProvider.LoadAsync(language);
            await using var services = CreateServices();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));

            Assert.Contains(definition.PageTexts["ColorIntroductionLead"], html);
            Assert.Contains("class=\"app-page color-introduction\"", html);
            Assert.Contains("class=\"app-page-hero color-introduction-hero\"", html);
            Assert.Matches("class=\"color-introduction-hero-image\" src=\"images/introduction-hero.png\" alt(?:=\"\")? aria-hidden=\"true\"", html);
            Assert.Contains("href=\"mindcolors\"", html);
            Assert.Contains("class=\"app-link-button color-introduction-link\"", html);
            Assert.Equal(Enum.GetValues<SurveyColor>().Length,
                html.Split("class=\"app-link-button color-introduction-example-link\"", StringSplitOptions.None).Length - 1);
            foreach (var color in Enum.GetValues<SurveyColor>())
            {
                var name = color.ToString().ToLowerInvariant();
                var exampleReportLabel = definition.PageTexts["ColorIntroductionExampleReportFor"]
                    .Replace("{0}", definition.ColorNames[color], StringComparison.Ordinal);
                Assert.Contains(definition.ColorNames[color], html);
                Assert.Contains(definition.ColorIntroductionStories[color], html);
                Assert.Contains($"id=\"portrait-{name}\"", html);
                Assert.Contains($"src=\"images/survey-profile-{name}.png\"", html);
                Assert.Contains($"href=\"mindcolors/report?example={color}\"", html);
                Assert.Contains(exampleReportLabel, html);
                Assert.Contains($"aria-label=\"{exampleReportLabel}\"", html);
                if (definition.ReportReflection is { } reflection)
                {
                    Assert.Contains(reflection.ColorPromptsTitle, html);
                    foreach (var prompt in definition.ColorReflectionPrompts[color])
                    {
                        Assert.Contains(prompt, html);
                    }
                }
            }
            Assert.NotNull(definition.BookReference);
            Assert.Contains(definition.BookReference.Title, html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task PolishPortraitsHaveTheRequestedLengthAndIntroduction()
    {
        var definition = await ContentProvider.LoadAsync("pl");
        Assert.StartsWith("Wyobraź sobie człowieka, który mówi o tym, jak myśli i działa…",
            definition.PageTexts["ColorIntroductionLead"]);
        foreach (var color in Enum.GetValues<SurveyColor>())
        {
            var story = definition.ColorIntroductionStories[color];
            Assert.NotNull(story);
            Assert.InRange(story.Length, 500, 1000);
        }
    }

    [Fact]
    public void IntroductionRouteIsPublic()
    {
        var type = typeof(SurveyIntroduction);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/survey/introduction");
        Assert.NotNull(type.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData("pl", "Wprowadzenie")]
    [InlineData("en", "Introduction")]
    [InlineData("uk", "Вступ")]
    public void IntroductionMenuLabelIsLocalized(string language, string label)
    {
        var resources = new ResourceManager("Ebadanie.LocalizationResource", typeof(LocalizationResource).Assembly);
        Assert.Equal(label, resources.GetString("SidebarColorDescription", CultureInfo.GetCultureInfo(language)));
    }

    [Theory]
    [InlineData("pl", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona:", "Erikson, T. (2024).", "Otoczeni przez idiotów", " (M. Maruszkin, Trans.). Wielka Litera.", "4LWa0AEACAAJ")]
    [InlineData("pl-PL", "Inspiracją do powstania narzędzia jest książka Thomasa Eriksona:", "Erikson, T. (2024).", "Otoczeni przez idiotów", " (M. Maruszkin, Trans.). Wielka Litera.", "4LWa0AEACAAJ")]
    [InlineData("en", "This tool was inspired by Thomas Erikson's book:", "Erikson, T. (2019).", "Surrounded by idiots: The four types of human behaviour (or, how to understand those who cannot be understood)", ". Vermilion.", "qs__uwEACAAJ")]
    [InlineData("en-GB", "This tool was inspired by Thomas Erikson's book:", "Erikson, T. (2019).", "Surrounded by idiots: The four types of human behaviour (or, how to understand those who cannot be understood)", ". Vermilion.", "qs__uwEACAAJ")]
    [InlineData("uk", "Натхненням для створення інструмента стала книга Томаса Еріксона:", "Еріксон, Т. (2020).", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", ". Glagoslav Publications.", "JwDfDwAAQBAJ")]
    [InlineData("uk-UA", "Натхненням для створення інструмента стала книга Томаса Еріксона:", "Еріксон, Т. (2020).", "В оточенні ідіотів, або як зрозуміти тих, кого неможливо зрозуміти", ". Glagoslav Publications.", "JwDfDwAAQBAJ")]
    public async Task IntroductionEndsWithLocalizedBookReference(string language, string attribution, string authorYear, string title, string publication, string editionId)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = CreateServices();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<SurveyIntroduction>()).ToHtmlString()));
            var reference = (await ContentProvider.LoadAsync(language)).BookReference!;

            var url = $"https://books.google.com/books?id={editionId}";
            var href = $"href=\"{url}\"";
            Assert.Equal(attribution, reference.Inspiration);
            Assert.Equal(authorYear, reference.AuthorYear);
            Assert.Equal(title, reference.Title);
            Assert.Equal(publication, reference.Publication);
            Assert.Equal(url, reference.Url);
            Assert.Contains(attribution, html);
            Assert.Matches($@"{Regex.Escape(authorYear)} <cite\b[^>]*>{Regex.Escape(title)}</cite>{Regex.Escape(publication)}</p>\s*<a class=""app-link-button color-introduction-book-link"" {Regex.Escape(href)}[^>]*>{Regex.Escape(url)}</a>", html);
            Assert.True(html.IndexOf("href=\"mindcolors\"", StringComparison.Ordinal) < html.IndexOf(href, StringComparison.Ordinal));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("pl", "Poznaj opisy kolorów")]
    [InlineData("en", "Explore the color descriptions")]
    [InlineData("uk", "Ознайомитися з описами кольорів")]
    public async Task SurveyHeroLinksToLocalizedIntroduction(string language, string linkText)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddOptions()
                .AddScoped<Radzen.DialogService>()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyFlowState>()
                .AddSingleton(AuthConfiguration)
                .AddSingleton(TimeProvider.System)
                .AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(new ClaimsPrincipal()))
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = WebUtility.HtmlDecode(await RenderSurvey(renderer, new ClaimsPrincipal()));

            Assert.Contains("class=\"app-page survey-page\"", html);
            Assert.Contains("class=\"app-page-hero survey-hero\"", html);
            Assert.Contains("class=\"app-link-button survey-introduction-link\" href=\"mindcolors/introduction\"", html);
            Assert.Contains(linkText, html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("Development", false, false, true)]
    [InlineData("Production", false, false, false)]
    [InlineData("Production", true, false, true)]
    [InlineData("Production", true, true, false)]
    public async Task ShortcutVisibilityFollowsEnvironmentAndActiveSession(
        string environmentName, bool authenticated, bool expired, bool isVisible)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            var principal = authenticated
                ? new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("tid", "11111111-1111-1111-1111-111111111111"), new Claim("acct", "0"),
                     new Claim("urn:ebadanie:session-expires",
                         DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 10).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))], "test"))
                : new ClaimsPrincipal();
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddOptions()
                .AddScoped<Radzen.DialogService>()
                .AddSingleton<IWebHostEnvironment>(new TestEnvironment(environmentName))
                .AddSingleton<NavigationManager, TestNavigationManager>()
                .AddSingleton<IJSRuntime, TestJSRuntime>()
                .AddSingleton(ContentProvider)
                .AddSingleton<SurveyFlowState>()
                .AddSingleton(AuthConfiguration)
                .AddSingleton(TimeProvider.System)
                .AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(principal))
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            var html = await RenderSurvey(renderer, principal);

            Assert.Equal(isVisible, html.Contains("class=\"survey-dev-button\"", StringComparison.Ordinal));
            Assert.Equal(isVisible, html.Contains("Generate random data", StringComparison.Ordinal));
            if (isVisible)
            {
                Assert.Equal(2, html.Split("class=\"survey-dev-button\"", StringSplitOptions.None).Length - 1);
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("Production", 0, "active", true)]
    [InlineData("Production", 1, "active", true)]
    [InlineData("Production", 0, "anonymous", false)]
    [InlineData("Production", 1, "anonymous", false)]
    [InlineData("Production", 0, "expired", false)]
    [InlineData("Production", 1, "expired", false)]
    [InlineData("Development", 0, "anonymous", true)]
    [InlineData("Development", 1, "anonymous", true)]
    public async Task ShortcutClickChecksCurrentAuthentication(
        string environment, int buttonIndex, string session, bool allowed)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(2_000_000_000);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("tid", "11111111-1111-1111-1111-111111111111"), new Claim("acct", "0"),
             new Claim("urn:ebadanie:session-expires",
                 now.AddMinutes(10).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))], "test"));
        var auth = new TestAuthenticationStateProvider(principal);
        var clock = new TestClock { Now = now };
        var navigation = new TestNavigationManager();
        var flow = new SurveyFlowState();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddOptions()
            .AddScoped<Radzen.DialogService>()
            .AddSingleton<IWebHostEnvironment>(new TestEnvironment(environment))
            .AddSingleton<NavigationManager>(navigation)
            .AddSingleton<IJSRuntime, InteractiveTestJSRuntime>()
            .AddSingleton(ContentProvider)
            .AddSingleton(flow)
            .AddSingleton(AuthConfiguration)
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton<AuthenticationStateProvider>(auth)
            .BuildServiceProvider();
        await using var renderer = new EventTestRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var previousCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
                var eventIds = await renderer.RenderSurveyAndGetShortcutEvents(principal);
                Assert.Equal(2, eventIds.Count);
                if (session == "anonymous")
                    auth.Principal = new ClaimsPrincipal();
                if (session == "expired")
                    clock.Now = now.AddMinutes(10);
#pragma warning disable BL0006
                await renderer.DispatchEventAsync(eventIds[buttonIndex], null, new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
#pragma warning restore BL0006
            }
            finally
            {
                CultureInfo.CurrentUICulture = previousCulture;
            }
        });
        Assert.All(flow.Definition.Rows, row => Assert.Equal(allowed, flow.Session.GetAnswer(row.Id).IsConfirmed));
        if (allowed)
        {
            Assert.NotNull(flow.Result);
            Assert.Null(flow.SavedReport);
            Assert.Equal(buttonIndex == 1 ? "/mindcolors/report" : null, navigation.LastUri);
        }
        else
        {
            Assert.Null(flow.Result);
            Assert.Null(navigation.LastUri);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static Task<string> RenderSurvey(HtmlRenderer renderer, ClaimsPrincipal principal) =>
        renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = Task.FromResult(new AuthenticationState(principal)),
                ["ChildContent"] = (RenderFragment)(builder =>
                {
                    builder.OpenComponent<Survey>(0);
                    builder.CloseComponent();
                })
            });
            return (await renderer.RenderComponentAsync<CascadingValue<Task<AuthenticationState>>>(parameters)).ToHtmlString();
        });

    private sealed class TestAuthenticationStateProvider(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public ClaimsPrincipal Principal { get; set; } = principal;
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(Principal));
    }

#pragma warning disable BL0006
    private sealed class EventTestRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public async Task<List<ulong>> RenderSurveyAndGetShortcutEvents(ClaimsPrincipal principal)
        {
            var root = new CascadingValue<Task<AuthenticationState>>();
            var id = AssignRootComponentId(root);
            await RenderRootComponentAsync(id, ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = Task.FromResult(new AuthenticationState(principal)),
                ["ChildContent"] = (RenderFragment)(builder =>
                {
                    builder.OpenComponent<Survey>(0);
                    builder.CloseComponent();
                })
            }));
            var rootFrames = GetCurrentRenderTreeFrames(id);
            var surveyFrame = rootFrames.Array.Take(rootFrames.Count)
                .Single(frame => frame.FrameType == RenderTreeFrameType.Component && frame.ComponentType == typeof(Survey));
            var frames = GetCurrentRenderTreeFrames(surveyFrame.ComponentId);
            var result = new List<ulong>();
            for (var i = 0; i < frames.Count; i++)
            {
                if (frames.Array[i].FrameType != RenderTreeFrameType.Element || frames.Array[i].ElementName != "button")
                    continue;
                var isShortcut = false;
                ulong eventId = 0;
                for (var j = i + 1; j < frames.Count && frames.Array[j].FrameType == RenderTreeFrameType.Attribute; j++)
                {
                    var attribute = frames.Array[j];
                    if (attribute.AttributeName == "class" && Equals(attribute.AttributeValue, "survey-dev-button"))
                        isShortcut = true;
                    if (attribute.AttributeName == "onclick")
                        eventId = attribute.AttributeEventHandlerId;
                }
                if (isShortcut)
                    result.Add(eventId);
            }
            return result;
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) => throw new InvalidOperationException("Rendering failed.", exception);
    }
#pragma warning restore BL0006

    private ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging()
        .AddLocalization()
        .AddOptions()
        .AddSingleton(ContentProvider)
        .BuildServiceProvider();

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/survey");
        public string? LastUri { get; private set; }
        protected override void NavigateToCore(string uri, bool forceLoad) => LastUri = uri;
        protected override void NavigateToCore(string uri, NavigationOptions options) => LastUri = uri;
    }

    private sealed class TestJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new InvalidOperationException("JavaScript is not available during static rendering.");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            throw new InvalidOperationException("JavaScript is not available during static rendering.");
    }

    private sealed class InteractiveTestJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public TestEnvironment(string environmentName = "Development") => EnvironmentName = environmentName;

        public string ApplicationName { get; set; } = "ebadanie";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; }
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
