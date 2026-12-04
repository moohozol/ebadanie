using System.Security.Claims;
using System.Globalization;
using System.Resources;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using Ebadanie.Features.Contact;
using Ebadanie.Features.MindColors;
using PlanningPage = Ebadanie.Features.MindColors.Planning.Planning;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using SqlConnectionStringBuilder = Microsoft.Data.SqlClient.SqlConnectionStringBuilder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MimeKit;
using Radzen;
using Radzen.Blazor;
using Xunit;

namespace Ebadanie.Tests;

public sealed class PlanningTests
{
    [Fact]
    public async Task InvitationIsReusableForResendButCompletesOnlyOnceAndProtectsReport()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Pierwszy");
        var colleague = fixture.User("Drugi");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        var id = (await fixture.Service.ListAsync(colleague)).Single().Id;
        var first = (await fixture.Service.GetInvitationAsync(admin, id))!.Value;
        var second = (await fixture.Service.GetInvitationAsync(colleague, id))!.Value;
        Assert.Equal(first.Token, second.Token);
        Assert.Equal(43, first.Token.Length);
        Assert.True(await fixture.Service.IsValidInvitationAsync(first.Token));
        Assert.False(await fixture.Service.IsValidInvitationAsync(new string('A', 43)));
        Assert.Null(await fixture.Service.LoadReportAsync(admin, id));

        await using (var db = fixture.Factory.CreateDbContext())
        {
            var stored = await db.PlannedSurveys.SingleAsync();
            Assert.NotEqual(first.Token, stored.TokenHash);
            Assert.DoesNotContain(first.Token, stored.ProtectedToken!);
        }

        Assert.True(await fixture.Service.CompleteAsync(first.Token, Snapshot()));
        Assert.False(await fixture.Service.CompleteAsync(first.Token, Snapshot()));
        Assert.False(await fixture.Service.IsValidInvitationAsync(first.Token));
        Assert.NotNull(await fixture.Service.LoadReportAsync(colleague, id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => fixture.Service.LoadReportAsync(new ClaimsPrincipal(), id));
        Assert.Null(await fixture.Service.LoadReportAsync(admin, Guid.NewGuid()));
        Assert.False(await fixture.Service.DeleteAsync(admin, id, false));
        Assert.True(await fixture.Service.DeleteAsync(colleague, id, true));
        Assert.Null(await fixture.Service.LoadReportAsync(admin, id));
        await using (var db = fixture.Factory.CreateDbContext())
            Assert.Empty(await db.Reports.ToListAsync());
    }

    [Fact]
    public async Task ExpiryAndEditsInvalidateOldInvitationAndGenerateDistinctTokens()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        var id = (await fixture.Service.ListAsync(admin)).Single().Id;
        var first = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        fixture.Clock.Now = fixture.Clock.Now.AddDays(7);
        Assert.False(await fixture.Service.IsValidInvitationAsync(first));
        Assert.False(await fixture.Service.CompleteAsync(first, Snapshot()));
        var second = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        Assert.NotEqual(first, second);
        Assert.True(await fixture.Service.UpdateAsync(admin, id, "Inny", "inna@example.test"));
        Assert.False(await fixture.Service.IsValidInvitationAsync(second));
        var third = (await fixture.Service.GetInvitationAsync(admin, id))!.Value;
        Assert.NotEqual(second, third.Token);
        Assert.Equal("inna@example.test", third.Email);
    }

    [Fact]
    public async Task CompletedInvitationCanBeRetakenWithoutLosingReportUntilReplacement()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        var id = await fixture.Service.CreateAsync(admin, "Projekt", "person@example.test");
        var originalToken = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        Assert.True(await fixture.Service.CompleteAsync(originalToken, Snapshot()));
        var originalEntry = Assert.Single(await fixture.Service.ListAsync(admin));
        var originalReport = Assert.IsType<Guid>(originalEntry.ReportId);

        fixture.Clock.Now = fixture.Clock.Now.AddDays(1);
        Assert.Null(await fixture.Service.GetInvitationAsync(admin, id));
        var correction = (await fixture.Service.GetInvitationAsync(admin, id, true))!.Value.Token;
        Assert.NotEqual(originalToken, correction);
        Assert.Equal(correction, (await fixture.Service.GetInvitationAsync(admin, id, true))!.Value.Token);
        var pendingCorrection = Assert.Single(await fixture.Service.ListAsync(admin));
        Assert.Equal(originalEntry.CompletedTicks, pendingCorrection.CompletedTicks);
        Assert.Equal(originalReport, pendingCorrection.ReportId);
        Assert.Equal(correction, fixture.Service.GetCode(admin, pendingCorrection));
        Assert.Equal("pl", (await fixture.Service.LoadReportAsync(admin, id))!.Language);

        fixture.Clock.Now = fixture.Clock.Now.AddDays(7);
        Assert.False(await fixture.Service.IsValidInvitationAsync(correction));
        Assert.False(await fixture.Service.CompleteAsync(correction, Snapshot()));
        Assert.Equal(originalReport, Assert.Single(await fixture.Service.ListAsync(admin)).ReportId);
        var renewed = (await fixture.Service.GetInvitationAsync(admin, id, true))!.Value.Token;
        Assert.NotEqual(correction, renewed);
        var brokenConfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EbadanieStorage:EncryptionKey"] = "invalid"
        }).Build();
        var brokenService = new PlanningService(fixture.Factory,
            new ReportStorage(fixture.Factory, brokenConfiguration, fixture.Clock),
            new EphemeralDataProtectionProvider(), brokenConfiguration, fixture.Clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            brokenService.CompleteAsync(renewed, Snapshot()));
        Assert.True(await fixture.Service.IsValidInvitationAsync(renewed));
        Assert.Equal(originalReport, Assert.Single(await fixture.Service.ListAsync(admin)).ReportId);
        var results = await Task.WhenAll(
            fixture.Service.CompleteAsync(renewed, Snapshot() with { Language = "en" }),
            fixture.Service.CompleteAsync(renewed, Snapshot() with { Language = "en" }));
        Assert.Single(results, x => x);
        Assert.False(await fixture.Service.IsValidInvitationAsync(renewed));
        var updated = Assert.Single(await fixture.Service.ListAsync(admin));
        Assert.NotEqual(originalReport, updated.ReportId);
        Assert.Equal("en", (await fixture.Service.LoadReportAsync(admin, id))!.Language);
        await using (var db = fixture.Factory.CreateDbContext())
        {
            Assert.Equal(2, await db.Reports.CountAsync());
            Assert.Single(await db.PlannedSurveys.Where(x => x.ReportId == updated.ReportId).ToListAsync());
        }

        fixture.Clock.Now = new DateTimeOffset(2027, 12, 4, 0, 0, 0, TimeSpan.Zero);
        await PlanningRetentionService.RemoveExpiredAsync(fixture.Factory, fixture.Clock.Now);
        await using (var db = fixture.Factory.CreateDbContext())
        {
            Assert.False(await db.Reports.AnyAsync(x => x.Id == originalReport));
            Assert.True(await db.Reports.AnyAsync(x => x.Id == updated.ReportId));
        }
    }

    [Fact]
    public async Task ConcurrentCompletionCreatesOnlyOneLinkedReport()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        var id = (await fixture.Service.ListAsync(admin)).Single().Id;
        var token = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        var results = await Task.WhenAll(
            fixture.Service.CompleteAsync(token, Snapshot()),
            fixture.Service.CompleteAsync(token, Snapshot()));
        Assert.Single(results, x => x);
        await using var db = fixture.Factory.CreateDbContext();
        Assert.Equal(1, await db.Reports.CountAsync());
        Assert.NotNull((await db.PlannedSurveys.SingleAsync()).ReportId);
    }

    [Fact]
    public async Task FailedReportEncryptionDoesNotConsumeInvitation()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        var id = (await fixture.Service.ListAsync(admin)).Single().Id;
        var token = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        var badConfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EbadanieStorage:EncryptionKey"] = "invalid"
        }).Build();
        var brokenStorage = new ReportStorage(fixture.Factory, badConfiguration, fixture.Clock);
        var brokenService = new PlanningService(fixture.Factory, brokenStorage,
            new EphemeralDataProtectionProvider(), badConfiguration, fixture.Clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => brokenService.CompleteAsync(token, Snapshot()));
        Assert.True(await fixture.Service.IsValidInvitationAsync(token));
        Assert.Null(await fixture.Service.LoadReportAsync(admin, id));
        await using var db = fixture.Factory.CreateDbContext();
        Assert.Empty(await db.Reports.ToListAsync());
    }

    [Fact]
    public async Task RetentionRemovesOnlyExpiredInvitationsAndTheirReports()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Stary", "stary@example.test");
        var oldId = (await fixture.Service.ListAsync(admin)).Single().Id;
        var token = (await fixture.Service.GetInvitationAsync(admin, oldId))!.Value.Token;
        Assert.True(await fixture.Service.CompleteAsync(token, Snapshot()));
        fixture.Clock.Now = fixture.Clock.Now.AddYears(1);
        await fixture.Service.CreateAsync(admin, "Nowy", "nowy@example.test");
        await PlanningRetentionService.RemoveExpiredAsync(fixture.Factory, fixture.Clock.Now);
        var remaining = await fixture.Service.ListAsync(admin);
        Assert.Equal("Nowy", Assert.Single(remaining).Project);
        await using var db = fixture.Factory.CreateDbContext();
        Assert.Empty(await db.Reports.ToListAsync());
    }

    [Fact]
    public async Task ListOrdersByAdministratorProjectAndPendingBeforeCompleted()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var a = fixture.User("A");
        var b = fixture.User("B");
        await fixture.Service.CreateAsync(b, "A", "b@example.test");
        await fixture.Service.CreateAsync(a, "B", "a-b@example.test");
        await fixture.Service.CreateAsync(a, "A", "completed@example.test");
        var completed = (await fixture.Service.ListAsync(a)).Single(x => x.Email == "completed@example.test");
        var token = (await fixture.Service.GetInvitationAsync(a, completed.Id))!.Value.Token;
        Assert.True(await fixture.Service.CompleteAsync(token, Snapshot()));
        await fixture.Service.CreateAsync(a, "A", "pending@example.test");
        Assert.Equal(new[] { "pending@example.test", "completed@example.test", "a-b@example.test", "b@example.test" },
            (await fixture.Service.ListAsync(b)).Select(x => x.Email));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Service.ListAsync(new ClaimsPrincipal()));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateAsync(a, "A", "x@example.test\r\nBcc: other@example.test"));
        fixture.Clock.Now = fixture.Clock.Now.AddYears(1);
        Assert.Null(await fixture.Service.LoadReportAsync(a, completed.Id));
    }

    [Fact]
    public async Task InvitationMailUsesFakeTransportAndIncludesOnlyItsIntendedRecipientAndLink()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        var transport = new FakeTransport();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ContactSmtp:Mailbox"] = "sender@example.test"
        }).Build();
        await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var sender = new InvitationMailSender(configuration, new FakeTokenProvider(), transport,
            services.GetRequiredService<IStringLocalizer<LocalizationResource>>());
        var link = new Uri("https://example.test/mindcolors/invitation#invitation=abc");
        await sender.SendAsync("person@example.test", link, CancellationToken.None);
        var message = Assert.IsType<MimeMessage>(transport.Message);
        Assert.Equal("person@example.test", Assert.Single(message.To.Mailboxes).Address);
        Assert.Contains(link.AbsoluteUri, message.TextBody);
        Assert.Contains("7 dni", message.TextBody);
        Assert.Equal("fake", transport.Token);
    }

    [Fact]
    public async Task InvitationMailDoesNotHideDeliveryFailure()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ContactSmtp:Mailbox"] = "sender@example.test"
        }).Build();
        await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var sender = new InvitationMailSender(configuration, new FakeTokenProvider(), new FailingTransport(),
            services.GetRequiredService<IStringLocalizer<LocalizationResource>>());
        await Assert.ThrowsAsync<IOException>(() =>
            sender.SendAsync("person@example.test", new Uri("https://example.test/"), CancellationToken.None));
    }

    [Fact]
    public async Task PlanningUiRequiresAuthorizationAndDisablesPendingReport()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        Assert.True(Attribute.IsDefined(typeof(PlanningPage), typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute)));
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<PlanningPage>()).ToHtmlString()));
        Assert.True(html.Contains("Planowanie badań"), html);
        Assert.Contains("Oczekujące", html);
        Assert.Contains("images/planning-hero.png", html);
        Assert.Contains("aria-labelledby=\"planning-status-label\"", html);
        Assert.Contains("id=\"planning-search\"", html);
        Assert.Contains("Szukaj w rekordach, po dacie lub ID raportu", html);
        Assert.Contains("class=\"app-link-button\"", html);
        Assert.Matches("<button[^>]*disabled[^>]*>\\s*Podejrzyj raport", html);
    }

    [Fact]
    public async Task StatusSelectionComposesWithGridFilteringSortingAndPaging()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await using (var db = fixture.Factory.CreateDbContext())
        {
            for (var i = 0; i < 12; i++)
                db.PlannedSurveys.Add(new PlannedSurvey
                {
                    Id = Guid.NewGuid(), AdministratorId = "Admin", AdministratorName = "Admin",
                    Project = $"Projekt {i:00}", Email = $"pending{i}@example.test",
                    CreatedTicks = fixture.Clock.Now.UtcTicks
                });
            db.PlannedSurveys.Add(new PlannedSurvey
            {
                Id = Guid.NewGuid(), AdministratorId = "Admin", AdministratorName = "Admin",
                Project = "Projekt 01", Email = "completed@example.test",
                CreatedTicks = fixture.Clock.Now.UtcTicks, CompletedTicks = fixture.Clock.Now.UtcTicks
            });
            await db.SaveChangesAsync();
        }

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, InteractiveTestJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new PlanningEventRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderPage();
            var grid = renderer.Grid(root);
            var dropdown = renderer.StatusDropdown(root);
            Assert.Equal("all", dropdown.Value);
            Assert.Equal(13, Assert.IsAssignableFrom<IEnumerable<PlannedSurvey>>(grid.Data).Count());

            await grid.GoToPage(1);
            Assert.Equal(1, grid.CurrentPage);
            await renderer.SelectStatus(root, "completed");
            Assert.Equal(0, grid.CurrentPage);
            Assert.Equal("completed@example.test", Assert.Single(grid.View).Email);

            await renderer.SelectStatus(root, "pending");
            Assert.All(Assert.IsAssignableFrom<IEnumerable<PlannedSurvey>>(grid.Data), row => Assert.Null(row.CompletedTicks));
            grid.Sorts.Add(new SortDescriptor { Property = nameof(PlannedSurvey.Project), SortOrder = SortOrder.Descending });
            var project = grid.ColumnsCollection.Single(column => column.Property == nameof(PlannedSurvey.Project));
            project.SetFilterValue("Projekt 0");
            await grid.Reload();
            Assert.Equal(Enumerable.Range(0, 10).Reverse().Select(i => $"Projekt {i:00}"),
                grid.View.Select(row => row.Project));

            await renderer.SelectStatus(root, "completed");
            Assert.Equal("completed@example.test", Assert.Single(grid.View).Email);
            await renderer.SelectStatus(root, "pending");
            Assert.Equal(Enumerable.Range(0, 10).Reverse().Select(i => $"Projekt {i:00}"),
                grid.View.Select(row => row.Project));
            await renderer.SelectStatus(root, "all");
            Assert.Equal(11, grid.View.Count());
            await grid.GoToPage(1);
            Assert.Equal(1, grid.CurrentPage);
            await renderer.Search(root, "Projekt 01");
            Assert.Equal(0, grid.CurrentPage);
            Assert.Equal(2, grid.View.Count());
            await renderer.Search(root, "");
            Assert.Equal(11, grid.View.Count());
            Assert.Equal("Projekt 09", grid.View.First().Project);
        });
    }

    [Fact]
    public async Task LiveSearchMatchesVisibleFieldsCodesAndInvitationLinks()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var firstAdmin = fixture.User("Alicja Nowak");
        var secondAdmin = fixture.User("Tomasz Kowalski");
        await fixture.Service.CreateAsync(firstAdmin, "Projekt Alfa", "alfa@example.test");
        fixture.Clock.Now = fixture.Clock.Now.AddDays(1);
        await fixture.Service.CreateAsync(secondAdmin, "Projekt Beta", "beta@example.test");
        var entries = await fixture.Service.ListAsync(firstAdmin);
        var firstId = entries.Single(row => row.Project == "Projekt Alfa").Id;
        var secondId = entries.Single(row => row.Project == "Projekt Beta").Id;
        var activeCode = (await fixture.Service.GetInvitationAsync(firstAdmin, firstId))!.Value.Token;
        var completedCode = (await fixture.Service.GetInvitationAsync(secondAdmin, secondId))!.Value.Token;
        fixture.Clock.Now = fixture.Clock.Now.AddDays(1);
        Assert.True(await fixture.Service.CompleteAsync(completedCode, Snapshot()));
        var reportId = (await fixture.Service.ListAsync(firstAdmin)).Single(row => row.Id == secondId).ReportId!.Value;

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(firstAdmin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, InteractiveTestJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new PlanningEventRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderPage();
            var grid = renderer.Grid(root);
            foreach (var term in new[] { "alicja", "ALFA", "alfa@example.test", "oczekujące", activeCode[..10],
                         $"https://example.test/mindcolors/invitation#invitation={activeCode}",
                         "04.12.2026", "2026-12-04", "2026.12.04", "12/4/2026", "4 grudnia 2026", "2026-12-12" })
            {
                await renderer.Search(root, term);
                Assert.Equal("Projekt Alfa", Assert.Single(grid.View).Project);
            }

            foreach (var term in new[] { "kowalski", "beta@example.test", "ukończone", "wykorzystany",
                         "05/12/2026", "2026-12-06", "6.12.2026 00:00", reportId.ToString().ToUpperInvariant() })
            {
                await renderer.Search(root, term);
                Assert.Equal("Projekt Beta", Assert.Single(grid.View).Project);
            }

            await renderer.Search(root, completedCode);
            Assert.Empty(grid.View);
            await renderer.Search(root, "ukończone");
            await renderer.SelectStatus(root, "pending");
            Assert.Empty(grid.View);
            await renderer.SelectStatus(root, "all");
            Assert.Equal("Projekt Beta", Assert.Single(grid.View).Project);

            var previous = renderer.Search(root, "alfa");
            await Task.Delay(25);
            var latest = renderer.Search(root, "beta");
            await Task.WhenAll(previous, latest);
            Assert.Equal("Projekt Beta", Assert.Single(grid.View).Project);
            await renderer.Search(root, "  ");
            Assert.Equal(2, grid.View.Count());
        });
    }

    [Fact]
    public async Task LiveSearchMatchesUnsentAndExpiredCodeStates()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Niewysłane", "unsent@example.test");
        await fixture.Service.CreateAsync(admin, "Wygasłe", "expired@example.test");
        var expiredId = (await fixture.Service.ListAsync(admin)).Single(row => row.Project == "Wygasłe").Id;
        var expiredCode = (await fixture.Service.GetInvitationAsync(admin, expiredId))!.Value.Token;
        fixture.Clock.Now = fixture.Clock.Now.AddDays(8);

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, InteractiveTestJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new PlanningEventRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderPage();
            var grid = renderer.Grid(root);
            await renderer.Search(root, "nie wysłano");
            Assert.Equal("Niewysłane", Assert.Single(grid.View).Project);
            await renderer.Search(root, "wygasł");
            Assert.Equal("Wygasłe", Assert.Single(grid.View).Project);
            await renderer.Search(root, expiredCode);
            Assert.Empty(grid.View);
        });
    }

    [Fact]
    public async Task SavingRefreshesGridPreservesFiltersAndShowsNewRecordOnItsPage()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        for (var i = 0; i < 12; i++)
            await fixture.Service.CreateAsync(admin, $"Projekt {i:00}", $"person{i}@example.test");

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, InteractiveTestJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new PlanningEventRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderPage();
            var grid = renderer.Grid(root);
            await grid.GoToPage(1);
            await renderer.Save(root, "Projekt 99", "new@example.test");
            Assert.Equal(1, grid.CurrentPage);
            Assert.Contains(grid.PagedView, row => row.Email == "new@example.test");
            Assert.Contains(await fixture.Service.ListAsync(admin), row => row.Email == "new@example.test");

            await renderer.SelectStatus(root, "completed");
            await renderer.Search(root, "inny projekt");
            await renderer.Save(root, "Projekt 98", "filtered@example.test");
            Assert.Empty(grid.View);
            Assert.Equal("completed", renderer.StatusDropdown(root).Value);
            Assert.Contains("nie jest widoczne przez aktywne filtry", renderer.Text(root));
            Assert.Contains(await fixture.Service.ListAsync(admin), row => row.Email == "filtered@example.test");

            await renderer.SelectStatus(root, "all");
            await renderer.Search(root, "Projekt 98");
            Assert.Equal("filtered@example.test", Assert.Single(grid.View).Email);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingPlanningTableProducesSafeLocalGuidance(bool development)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database, "20261201180000_MoveReportsToMindColorsSchema");
        var admin = fixture.User("Admin");
        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment>(new TestEnvironment { EnvironmentName = development ? "Development" : "Production" })
            .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<PlanningPage>()).ToHtmlString()));
        Assert.Contains("Nie udało się wykonać operacji.", html);
        var localDb = new SqlConnectionStringBuilder(database.ConnectionString).DataSource
            .StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase);
        if (development && localDb)
            Assert.Contains("W lokalnej bazie brakuje tabeli planowania.", html);
        else
            Assert.DoesNotContain("W lokalnej bazie brakuje tabeli planowania.", html);
        Assert.DoesNotContain("Invalid object name", html);
    }

    [Theory]
    [InlineData("pl", "Planowanie badań", "Oczekujące", "Zaproszenie do kwestionariusza MindColors", "Podaj poprawną nazwę projektu", "4 grudnia 2026")]
    [InlineData("en", "Survey planning", "Pending", "Invitation to the MindColors questionnaire", "Enter a valid project name", "4 December 2026")]
    [InlineData("uk", "Планування досліджень", "Очікується", "Запрошення до анкети MindColors", "Введіть коректну назву проєкту", "4 грудня 2026")]
    public async Task PlanningAndMailAreLocalized(string language, string title, string pending, string subject, string failure, string date)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Example project", "person@example.test");
        var transport = new FakeTransport();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ContactSmtp:Mailbox"] = "sender@example.test"
        }).Build();
        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization().AddRadzenComponents()
            .AddSingleton(fixture.Service)
            .AddSingleton<IInvitationMailSender, FakeMailSender>()
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<NavigationManager, TestNavigation>()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<TimeProvider>(fixture.Clock)
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<IJSRuntime, InteractiveTestJsRuntime>()
            .BuildServiceProvider();
        var localizer = services.GetRequiredService<IStringLocalizer<LocalizationResource>>();
        foreach (var key in new[] { "PlanningTitle", "PlanningSearchInfo", "PlanningNotSent", "PlanningExpired",
                     "PlanningFailure", "PlanningAddedFiltered", "PlanningDeleteConfirm", "PlanningMailAccepted",
                     "InvitationConsent", "InvitationRetention", "InvitationMailSubject", "InvitationMailBody" })
            Assert.False(localizer[key].ResourceNotFound, $"{language}: {key}");

        await new InvitationMailSender(configuration, new FakeTokenProvider(), transport, localizer)
            .SendAsync("person@example.test", new Uri("https://example.test/invitation#invitation=code"), CancellationToken.None);
        Assert.Equal(subject, transport.Message!.Subject);
        Assert.Contains("https://example.test/invitation#invitation=code", transport.Message.TextBody);

        await using var renderer = new PlanningEventRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderPage();
            Assert.Contains(title, renderer.Text(root));
            await renderer.Search(root, pending);
            Assert.Equal("person@example.test", Assert.Single(renderer.Grid(root).View).Email);
            await renderer.Search(root, date);
            Assert.Equal("person@example.test", Assert.Single(renderer.Grid(root).View).Email);
            await renderer.Save(root, "", "invalid-email");
            Assert.Contains(failure, renderer.Text(root));
        });
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("uk")]
    public void PlanningResourcesExistInEverySupportedLanguage(string language)
    {
        var resources = new ResourceManager(typeof(LocalizationResource));
        using var neutral = resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        using var translated = resources.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false)!;
        foreach (DictionaryEntry item in neutral)
        {
            var key = (string)item.Key;
            if (key.StartsWith("Planning", StringComparison.Ordinal) || key.StartsWith("Invitation", StringComparison.Ordinal))
                Assert.False(string.IsNullOrWhiteSpace(translated.GetString(key)), $"{language}: {key}");
        }
    }

#pragma warning disable BL0006
    private sealed class PlanningEventRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public async Task<int> RenderPage()
        {
            var id = AssignRootComponentId(InstantiateComponent(typeof(PlanningPage)));
            await RenderRootComponentAsync(id);
            return id;
        }

        public RadzenDataGrid<PlannedSurvey> Grid(int root) =>
            GetCurrentRenderTreeFrames(root).Array
                .First(frame => frame.FrameType == RenderTreeFrameType.Component &&
                    frame.ComponentType == typeof(RadzenDataGrid<PlannedSurvey>))
                .Component as RadzenDataGrid<PlannedSurvey> ?? throw new InvalidOperationException();

        public RadzenDropDown<string> StatusDropdown(int root) =>
            GetCurrentRenderTreeFrames(root).Array
                .First(frame => frame.FrameType == RenderTreeFrameType.Component &&
                    frame.ComponentType == typeof(RadzenDropDown<string>))
                .Component as RadzenDropDown<string> ?? throw new InvalidOperationException();

        public async Task SelectStatus(int root, string value)
        {
            var dropdown = StatusDropdown(root);
            await dropdown.ValueChanged.InvokeAsync(value);
            await dropdown.Change.InvokeAsync(value);
        }

        public async Task Search(int root, string value)
        {
            var input = GetCurrentRenderTreeFrames(root).Array
                .First(frame => frame.FrameType == RenderTreeFrameType.Component &&
                    frame.Component is RadzenTextBox textBox &&
                    textBox.Attributes?.TryGetValue("id", out var id) == true &&
                    Equals(id, "planning-search"));
            var frames = GetCurrentRenderTreeFrames(input.ComponentId);
            var handler = frames.Array.Take(frames.Count)
                .Single(frame => frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "oninput")
                .AttributeEventHandlerId;
            await DispatchEventAsync(handler, null, new ChangeEventArgs { Value = value });
        }

        public string Text(int root) => string.Concat(GetCurrentRenderTreeFrames(root).Array
            .Where(frame => frame.FrameType == RenderTreeFrameType.Text).Select(frame => frame.TextContent));

        public async Task Save(int root, string project, string email)
        {
            foreach (var (id, value) in new[] { ("planning-project", project), ("planning-email", email) })
            {
                var input = GetCurrentRenderTreeFrames(root).Array
                    .First(frame => frame.FrameType == RenderTreeFrameType.Component &&
                        frame.Component is RadzenTextBox textBox &&
                        textBox.Attributes?.TryGetValue("id", out var attribute) == true && Equals(attribute, id));
                var frames = GetCurrentRenderTreeFrames(input.ComponentId);
                var handler = frames.Array.Take(frames.Count)
                    .Single(frame => frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "onchange")
                    .AttributeEventHandlerId;
                await DispatchEventAsync(handler, null, new ChangeEventArgs { Value = value });
            }
            var page = GetCurrentRenderTreeFrames(root);
            var save = Array.FindIndex(page.Array, 0, page.Count, frame =>
                frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "id" &&
                Equals(frame.AttributeValue, "planning-save"));
            var click = page.Array.Skip(save + 1).First(frame =>
                frame.FrameType == RenderTreeFrameType.Attribute && frame.AttributeName == "onclick");
            await DispatchEventAsync(click.AttributeEventHandlerId, null, new MouseEventArgs());
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) => throw new InvalidOperationException("Rendering failed.", exception);
    }
#pragma warning restore BL0006

    [Fact]
    public async Task PlanningReportRendersAfterAsynchronousAuthorizedLoad()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        await using var database = await SqlServerTestDatabase.CreateAsync();
        var fixture = await Fixture.CreateAsync(database);
        var admin = fixture.User("Admin");
        await fixture.Service.CreateAsync(admin, "Projekt", "osoba@example.test");
        var id = (await fixture.Service.ListAsync(admin)).Single().Id;
        var token = (await fixture.Service.GetInvitationAsync(admin, id))!.Value.Token;
        Assert.True(await fixture.Service.CompleteAsync(token, Snapshot()));
        var flow = new SurveyFlowState();
        flow.SetPlanningReport(id);
        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization()
            .AddSingleton(MindColorsTestContent.Provider)
            .AddSingleton<SurveyReportPdfService>()
            .AddSingleton<IJSRuntime, StaticRenderJsRuntime>()
            .AddSingleton<TooltipService>()
            .AddSingleton(flow)
            .AddSingleton(fixture.Service)
            .AddSingleton<AuthenticationStateProvider>(new FixedAuth(admin))
            .AddSingleton<IWebHostEnvironment, TestEnvironment>()
            .AddSingleton<NavigationManager, TestNavigation>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<SurveyReport>()).ToHtmlString()));
        Assert.Contains("Twoje wyniki", html);
        Assert.Contains("Raport możesz wydrukować po pobraniu pliku PDF.", html);
        Assert.DoesNotContain("report-save-choice", html);
    }

    private static SurveyReportSnapshot Snapshot() => new(
        "pl", [new SurveyRowAnswer("row", ["private trait"], true)],
        new SurveyResult([new SurveyColorScore(SurveyColor.Red, 42, 70, 1)], SurveyColor.Red),
        new Dictionary<SurveyColor, SurveyScoreLevel> { [SurveyColor.Red] = SurveyScoreLevel.High },
        [new SurveyRecommendation(SurveyColor.Red, 4, [new SurveyRecommendationTrait("private trait", "private description")])])
    {
        ColorNames = new Dictionary<SurveyColor, string> { [SurveyColor.Red] = "Czerwony" }
    };

    private sealed class Fixture
    {
        private const string Tenant = "11111111-1111-1111-1111-111111111111";
        public required Factory Factory { get; init; }
        public required TestClock Clock { get; init; }
        public required PlanningService Service { get; init; }

        public ClaimsPrincipal User(string name) => new(new ClaimsIdentity(
        [
            new Claim("tid", Tenant), new Claim("acct", "0"), new Claim("oid", name),
            new Claim(ClaimTypes.Name, name),
            new Claim("urn:ebadanie:session-expires", Clock.Now.AddYears(3).ToUnixTimeSeconds().ToString())
        ], "test"));

        public static async Task<Fixture> CreateAsync(SqlServerTestDatabase database, string? targetMigration = null)
        {
            var factory = new Factory(new DbContextOptionsBuilder<ReportStorageContext>()
                .UseSqlServer(database.ConnectionString).Options);
            await using (var db = factory.CreateDbContext())
                await db.GetService<IMigrator>().MigrateAsync(targetMigration);
            var clock = new TestClock { Now = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero) };
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AzureAd:TenantId"] = Tenant,
                ["AzureAd:ClientId"] = "22222222-2222-2222-2222-222222222222",
                ["AzureAd:ClientSecret"] = "test",
                ["EbadanieStorage:EncryptionKey"] = Convert.ToBase64String(Enumerable.Range(0, 32).Select(x => (byte)x).ToArray())
            }).Build();
            var reports = new ReportStorage(factory, config, clock);
            return new Fixture
            {
                Factory = factory, Clock = clock,
                Service = new PlanningService(factory, reports, new EphemeralDataProtectionProvider(), config, clock)
            };
        }
    }

    private sealed class Factory(DbContextOptions<ReportStorageContext> options) : IDbContextFactory<ReportStorageContext>
    {
        public ReportStorageContext CreateDbContext() => new(options);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeTokenProvider : IContactTokenProvider
    {
        public Task<string> GetTokenAsync(CancellationToken cancellationToken) => Task.FromResult("fake");
    }

    private sealed class FakeTransport : IContactSmtpTransport
    {
        public MimeMessage? Message { get; private set; }
        public string? Token { get; private set; }
        public Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken)
        {
            Message = message;
            Token = token;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeMailSender : IInvitationMailSender
    {
        public Task SendAsync(string email, Uri link, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class InteractiveTestJsRuntime : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(T)!);

        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(default(T)!);
    }

    private sealed class FailingTransport : IContactSmtpTransport
    {
        public Task SendAsync(MimeMessage message, string mailbox, string token, CancellationToken cancellationToken) =>
            throw new IOException("fake failure");
    }

    private sealed class FixedAuth(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/mindcolors/planning");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ebadanie";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
