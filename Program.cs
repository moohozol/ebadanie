using Radzen;
using RadzenBlazorTemplate.Components;
using Microsoft.EntityFrameworkCore;
using RadzenBlazorTemplate.Data;
using Microsoft.AspNetCore.Identity;
using RadzenBlazorTemplate.Models;
using Microsoft.AspNetCore.OData;
using Microsoft.OData.ModelBuilder;
using Microsoft.AspNetCore.Components.Authorization;
using RadzenBlazorTemplate;
using Serilog;
using FluentValidation;
using RadzenBlazorTemplate.Features.Identity.Users;
using QuestPDF.Infrastructure;
using RadzenBlazorTemplate.Middleware;

var builder = WebApplication.CreateBuilder(args);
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
builder.Services.AddControllers();
builder.Services.AddValidatorsFromAssemblyContaining<ApplicationUserValidator>();
builder.Services.AddScoped<ILocalizer, ApplicationRadzenLocalizer>();
builder.Services.AddRadzenComponents();
builder.Services.AddRadzenCookieThemeService(options =>
{
    options.Name = "RadzenBlazorTemplateTheme";
    options.Duration = TimeSpan.FromDays(365);
});
builder.Services.AddHttpClient();
builder.Services.AddLocalization();
builder.Services.AddScoped<RadzenBlazorTemplate.RadzenBlazorTemplateService>();
builder.Services.AddDbContext<RadzenBlazorTemplate.Data.RadzenBlazorTemplateContext>(options =>
{
    options.UseSqlite(builder.Configuration.GetConnectionString("RadzenBlazorTemplateConnection"));
});
builder.Services.AddHttpClient("RadzenBlazorTemplate").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false }).AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddHeaderPropagation(o => o.Headers.Add("Cookie"));
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddScoped<RadzenBlazorTemplate.SecurityService>();
builder.Services.AddDbContext<ApplicationIdentityDbContext>(options =>
{
    options.UseSqlite(builder.Configuration.GetConnectionString("RadzenBlazorTemplateConnection"));
});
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
builder.Services.AddScoped<AuthenticationStateProvider, RadzenBlazorTemplate.ApplicationAuthenticationStateProvider>();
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
app.UseSerilogRequestLogging();
app.MapControllers();
app.UseRequestLocalization(options => options.AddSupportedCultures("pl", "en").AddSupportedUICultures("pl", "en").SetDefaultCulture("pl"));
app.UseHeaderPropagation();
app.MapStaticAssets();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Services.CreateScope().ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>().Database.Migrate();
app.Run();