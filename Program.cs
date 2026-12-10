using Radzen;
using Ebadanie.Components;
using Microsoft.EntityFrameworkCore;
using Ebadanie.Data;
using Microsoft.AspNetCore.Identity;
using Ebadanie.Models;
using Microsoft.AspNetCore.OData;
using Microsoft.OData.ModelBuilder;
using Microsoft.AspNetCore.Components.Authorization;
using Ebadanie;
using Serilog;
using FluentValidation;
using Ebadanie.Features.Identity.Users;
using Ebadanie.Middleware;
using Ebadanie.Features.Contact;
using Ebadanie.Features.Mail;
using Ebadanie.Features.MindColors;
using Ebadanie.Features.Account;
using Ebadanie.Features.InterpersonalCommunication;
using Ebadanie.Features.Eval360;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("application.json", optional: false, reloadOnChange: true);
DatabaseStartupPolicy.ValidateStartupOperations(
    builder.Configuration.GetValue<bool>("Database:ResetOnStartup"),
    builder.Configuration.GetValue<bool>("Database:AutoMigrate"));
builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

// Add services to the container.
var appInsightsConnectionString = builder.Configuration["ApplicationInsights:ConnectionString"]
    ?? builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];
if (!string.IsNullOrWhiteSpace(appInsightsConnectionString))
{
    builder.Services.AddApplicationInsightsTelemetry(options =>
    {
        options.ConnectionString = appInsightsConnectionString;
    });
}
builder.Services.AddApplicationDataProtection(builder.Environment, builder.Configuration);
builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddHubOptions(options => options.MaximumReceiveMessageSize = 10 * 1024 * 1024);
builder.Services.AddControllersWithViews();
builder.Services.AddValidatorsFromAssemblyContaining<ApplicationUserValidator>();
builder.Services.AddScoped<ILocalizer, ApplicationRadzenLocalizer>();
builder.Services.AddRadzenComponents();
builder.Services.AddRadzenCookieThemeService(options =>
{
    options.Name = "MindColorsTheme";
    options.Duration = TimeSpan.FromDays(365);
});
builder.Services.AddHttpClient();
builder.Services.AddLocalization();
builder.Services.AddSingleton<ContactRateLimiter>();
builder.Services.AddSingleton<InternalMailRateLimiter>();
builder.Services.AddSingleton<IContactTokenProvider, ContactTokenProvider>();
builder.Services.AddScoped<IContactSmtpTransport, ContactSmtpTransport>();
builder.Services.AddScoped<IContactMailSender, ContactMailSender>();
builder.Services.AddSingleton(new MindColorsPageContentProvider(
    Path.Combine(builder.Environment.ContentRootPath, "Features", "MindColors", "Data")));
builder.Services.AddSingleton(new CommunicationContentProvider(
    Path.Combine(builder.Environment.ContentRootPath, "Features", "InterpersonalCommunication", "Data")));
builder.Services.AddScoped<Ebadanie.Features.MindColors.SurveyFlowState>();
builder.Services.AddEval360Module(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddSingleton(TimeProvider.System);
var databaseProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
if (databaseProvider is not "SqlServer")
{
    throw new InvalidOperationException("Database:Provider must be SqlServer.");
}
var databaseConnection = builder.Configuration.GetConnectionString("Ebadanie")
    ?? throw new InvalidOperationException("The Ebadanie connection string must be configured.");
builder.Services.AddDbContextFactory<ReportStorageContext>(options =>
    options.UseSqlServer(databaseConnection));
builder.Services.AddScoped<ReportStorage>();
builder.Services.AddScoped<PlanningService>();
builder.Services.AddScoped<IInvitationMailSender, InvitationMailSender>();
builder.Services.AddHostedService<PlanningRetentionService>();
builder.Services.AddSingleton<SurveyReportPdfService>();
builder.Services.AddScoped<Ebadanie.EbadanieService>();
void ConfigureApplicationDatabase(DbContextOptionsBuilder options) =>
    options.UseSqlServer(databaseConnection);
builder.Services.AddDbContext<Ebadanie.Data.EbadanieContext>(ConfigureApplicationDatabase);
builder.Services.AddHttpClient("Ebadanie").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false }).AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddEntraAuthentication(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddScoped<AuthenticationStateProvider, EntraAuthenticationStateProvider>();
builder.Services.AddScoped<Ebadanie.SecurityService>();
builder.Services.AddDbContext<ApplicationIdentityDbContext>(ConfigureApplicationDatabase);
builder.Services.AddControllers().AddOData(o =>
{
    var oDataBuilder = new ODataConventionModelBuilder();
    oDataBuilder.EntitySet<ApplicationUser>("ApplicationUsers");
    var usersType = oDataBuilder.StructuralTypes.First(x => x.ClrType == typeof(ApplicationUser));
    usersType.AddProperty(typeof(ApplicationUser).GetProperty(nameof(ApplicationUser.Password)));
    usersType.AddProperty(typeof(ApplicationUser).GetProperty(nameof(ApplicationUser.ConfirmPassword)));
    oDataBuilder.EntitySet<ApplicationRole>("ApplicationRoles");
    o.AddRouteComponents("odata/Identity", oDataBuilder.GetEdmModel()).Count().Filter().OrderBy().Expand().Select().SetMaxTop(null).TimeZone = TimeZoneInfo.Utc;
});
await using var app = builder.Build();
if (!app.Environment.IsDevelopment())
    ApplicationDataProtection.VerifyReady(app.Services, ApplicationDataProtection.KeyDirectory,
        ApplicationDataProtection.ParseKeyUri(builder.Configuration["DataProtection:KeyVaultKeyUri"]));
var forwardingOptions = new ForwardedHeadersOptions()
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
forwardingOptions.KnownIPNetworks.Clear();
forwardingOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardingOptions);
app.UseExceptionHandler("/error", createScopeForErrors: true);
app.UseMiddleware<ResultExceptionMiddleware>();
// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    if (context.Request.Path.Equals("/mindcolors/report", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/survey/report", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/mindcolors/report/open", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/survey/report/open", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/mindcolors/invitation", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/mindcolors/planning", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
    await next();
});
app.UseSerilogRequestLogging();
app.MapControllers();
app.UseRequestLocalization(options => options.AddSupportedCultures("pl", "en", "uk").AddSupportedUICultures("pl", "en", "uk").SetDefaultCulture("pl"));
app.UseHeaderPropagation();
app.MapStaticAssets();
app.UseAuthentication();
app.UseMiddleware<CanonicalHostMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();