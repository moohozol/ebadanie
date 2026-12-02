using Radzen;
using MindColors.Components;
using Microsoft.EntityFrameworkCore;
using MindColors.Data;
using Microsoft.AspNetCore.Identity;
using MindColors.Models;
using Microsoft.AspNetCore.OData;
using Microsoft.OData.ModelBuilder;
using Microsoft.AspNetCore.Components.Authorization;
using MindColors;
using Serilog;
using FluentValidation;
using MindColors.Features.Identity.Users;
using QuestPDF.Infrastructure;
using MindColors.Middleware;
using MindColors.Features.Contact;
using MindColors.Features.Mail;
using MindColors.Features.MindColors;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("application.json", optional: false, reloadOnChange: true);
var questPdfLicenseSetting = builder.Configuration["QuestPDF:License"];
if (!Enum.TryParse<LicenseType>(questPdfLicenseSetting, true, out var questPdfLicense) ||
    !Enum.IsDefined(typeof(LicenseType), questPdfLicense))
{
    throw new InvalidOperationException("The 'QuestPDF:License' setting must contain a supported QuestPDF license type.");
}

QuestPDF.Settings.License = questPdfLicense;
builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

// Add services to the container.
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
builder.Services.Configure<MindColors.Features.MindColors.SurveySettings>(
    builder.Configuration.GetSection("Survey"));
builder.Services.AddScoped<MindColors.Features.MindColors.SurveyDefinitionProvider>();
builder.Services.AddScoped<MindColors.Features.MindColors.SurveyFlowState>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContextFactory<ReportStorageContext>(options =>
{
    var connection = builder.Configuration.GetConnectionString("MindColorsReports")
        ?? throw new InvalidOperationException("The MindColorsReports connection string must be configured.");
    options.UseSqlServer(connection);
});
builder.Services.AddScoped<ReportStorage>();
builder.Services.AddScoped<MindColors.MindColorsService>();
var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
if (databaseProvider is not ("SqlServer" or "Sqlite"))
{
    throw new InvalidOperationException("Database:Provider must be SqlServer or Sqlite.");
}
void ConfigureMindColorsDatabase(DbContextOptionsBuilder options)
{
    if (databaseProvider == "SqlServer")
        options.UseSqlServer(builder.Configuration.GetConnectionString("MindColorsConnection"));
    else
        options.UseSqlite(builder.Configuration.GetConnectionString("MindColorsConnection"));
}
builder.Services.AddDbContext<MindColors.Data.MindColorsContext>(ConfigureMindColorsDatabase);
builder.Services.AddHttpClient("MindColors").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false }).AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddScoped<MindColors.SecurityService>();
builder.Services.AddDbContext<ApplicationIdentityDbContext>(ConfigureMindColorsDatabase);
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>().AddEntityFrameworkStores<ApplicationIdentityDbContext>().AddDefaultTokenProviders();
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
builder.Services.AddScoped<AuthenticationStateProvider, MindColors.ApplicationAuthenticationStateProvider>();
var app = builder.Build();
var forwardingOptions = new ForwardedHeadersOptions()
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
forwardingOptions.KnownIPNetworks.Clear();
forwardingOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardingOptions);
app.UseMiddleware<ResultExceptionMiddleware>();
// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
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
        context.Request.Path.Equals("/survey/report/open", StringComparison.OrdinalIgnoreCase))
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
app.UseAuthorization();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>().Database.Migrate();
}
app.Run();