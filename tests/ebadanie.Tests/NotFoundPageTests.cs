using System.Globalization;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using NotFoundPage = Ebadanie.Components.Pages.NotFound;

namespace Ebadanie.Tests;

public sealed class NotFoundPageTests
{
    [Theory]
    [InlineData("pl", "Nie udało nam się znaleźć tej strony.", "Sprawdź adres lub wróć na stronę główną.", "Wróć na stronę główną")]
    [InlineData("en", "We couldn't find this page.", "Check the address or head back to the homepage.", "Return to homepage")]
    [InlineData("uk", "Не вдалося знайти цю сторінку.", "Перевірте адресу або поверніться на головну сторінку.", "Повернутися на головну")]
    public async Task PageRendersLocalizedMessageAndHomeLink(string language, string title, string message, string home)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

            var html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<NotFoundPage>()).ToHtmlString());
            html = WebUtility.HtmlDecode(html);

            Assert.Contains(title, html);
            Assert.Contains(message, html);
            Assert.Contains(home, html);
            Assert.Contains("href=\"/\"", html);
            Assert.Contains("src=\"images/not-found.svg\"", html);
            Assert.Contains("aria-hidden=\"true\"", html);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void NotFoundRouteAllowsAnonymousAccess()
    {
        Assert.Contains(typeof(NotFoundPage).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>(),
            route => route.Template == "/not-found");
        Assert.True(Attribute.IsDefined(typeof(NotFoundPage), typeof(AllowAnonymousAttribute)));
    }

    [Fact]
    public async Task ProductionWithoutKeyVaultConfigurationFailsBeforeServingRequests()
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(typeof(NotFoundPage).Assembly.Location);
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        startInfo.Environment["DataProtection__KeyVaultKeyUri"] = "";
        startInfo.Environment["Database__ResetOnStartup"] = "false";
        startInfo.Environment["Database__AutoMigrate"] = "false";
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);
            Assert.NotEqual(0, process.ExitCode);
            Assert.Contains("DataProtection:KeyVaultKeyUri", await errors);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            await Task.WhenAll(output, errors);
        }
    }

    [Fact]
    public async Task StartupRejectsAutomaticDatabaseOperationsBeforeDatabaseAccess()
    {
        foreach (var (settingName, expectedError) in new[]
        {
            ("Database__AutoMigrate", "Automatic database migrations are disabled"),
            ("Database__ResetOnStartup", "Startup database resets are disabled")
        })
        {
            var startInfo = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add(typeof(NotFoundPage).Assembly.Location);
            startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            startInfo.Environment[settingName] = "true";

            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await process.WaitForExitAsync(timeout.Token);

                Assert.NotEqual(0, process.ExitCode);
                Assert.Contains(expectedError, await errors);
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                await Task.WhenAll(output, errors);
            }
        }
    }

    [Fact]
    public async Task UnknownRouteReturnsLocalized404AndHomeIsAccessibleAnonymously()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(typeof(NotFoundPage).Assembly.Location);
        startInfo.ArgumentList.Add("--urls");
        startInfo.ArgumentList.Add($"http://127.0.0.1:{port}");
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["Database__Provider"] = "SqlServer";
        startInfo.Environment["Database__AutoMigrate"] = "false";
        startInfo.Environment["Database__ResetOnStartup"] = "false";
        startInfo.Environment["ConnectionStrings__Ebadanie"] = "Server=localhost;Database=notused;Integrated Security=true;TrustServerCertificate=true";
        startInfo.Environment["AzureAd__TenantId"] = "";
        startInfo.Environment["AzureAd__ClientId"] = "";
        startInfo.Environment["AzureAd__ClientSecret"] = "";

        using var server = Process.Start(startInfo)!;
        var output = server.StandardOutput.ReadToEndAsync();
        var errors = server.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}")
            };
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (true)
            {
                if (server.HasExited)
                    throw new InvalidOperationException($"App exited during startup: {await output}\n{await errors}");

                try
                {
                    using var ready = await client.GetAsync("/", timeout.Token);
                    break;
                }
                catch (HttpRequestException) when (!timeout.IsCancellationRequested)
                {
                    await Task.Delay(100, timeout.Token);
                }
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, "/missing-page?example=1");
            request.Headers.AcceptLanguage.ParseAdd("en");
            using var response = await client.SendAsync(request, timeout.Token);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(timeout.Token));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("We couldn't find this page.", html);
            Assert.Contains("href=\"/\"", html);
            Assert.Contains("Return to homepage", html);
            Assert.Contains("class=\"app-link-button not-found-home\"", html);

            using var home = await client.GetAsync("/", timeout.Token);
            Assert.Equal(HttpStatusCode.OK, home.StatusCode);
            using var page = await client.GetAsync("/not-found", timeout.Token);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            using var error = await client.GetAsync("/error", timeout.Token);
            var errorHtml = WebUtility.HtmlDecode(await error.Content.ReadAsStringAsync(timeout.Token));
            Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
            Assert.Contains("class=\"app-page error-page\"", errorHtml);
            Assert.DoesNotContain("sidebar-navigation", errorHtml);
            using (var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/Account/Login")
            {
                Content = new StringContent("{\"userName\":\"admin\",\"password\":\"admin\"}", System.Text.Encoding.UTF8, "application/json")
            })
            {
                using var rejected = await client.SendAsync(loginRequest, timeout.Token);
                Assert.Contains(rejected.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
                Assert.DoesNotContain(rejected.Headers, header => header.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase) && header.Value.Any(value => value.StartsWith(".AspNetCore.Cookies=", StringComparison.Ordinal)));
            }

            foreach (var path in new[] { "/Account/Register", "/Account/VerifySecurityCode", "/Account/ResetPassword", "/Account/ConfirmPasswordReset", "/Account/ChangePassword", "/Account/CurrentUser", "/odata/Identity/ApplicationUsers", "/odata/Identity/ApplicationRoles" })
            {
                using var form = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
                using var rejected = await client.PostAsync(path, form, timeout.Token);
                Assert.Contains(rejected.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
            }

            using (var login = await client.GetAsync("/Account/Login", timeout.Token))
                Assert.Equal(HttpStatusCode.ServiceUnavailable, login.StatusCode);

            foreach (var language in new[] { "pl", "en", "uk" })
            {
                foreach (var path in new[] { "/mindcolors", "/survey", "/mindcolors/introduction", "/survey/introduction", "/mindcolors/report", "/survey/report" })
                {
                    using var routeRequest = new HttpRequestMessage(HttpMethod.Get, path);
                    routeRequest.Headers.AcceptLanguage.ParseAdd(language);
                    using var routeResponse = await client.SendAsync(routeRequest, timeout.Token);
                    var routeHtml = WebUtility.HtmlDecode(await routeResponse.Content.ReadAsStringAsync(timeout.Token));
                    Assert.Equal(HttpStatusCode.OK, routeResponse.StatusCode);
                    Assert.Contains("class=\"app-page ", routeHtml);
                    Assert.Contains(path.EndsWith("/introduction") ? "color-introduction" :
                        path.EndsWith("/report") ? "survey-report-incomplete" : "survey-page", routeHtml);
                }
            }

            foreach (var path in new[] { "/application-users", "/application-roles", "/add-application-user", "/add-application-role", "/profile", "/securitycode" })
            {
                using var legacyPage = await client.GetAsync(path, timeout.Token);
                Assert.Equal(HttpStatusCode.NotFound, legacyPage.StatusCode);
            }
        }
        finally
        {
            if (!server.HasExited)
                server.Kill(entireProcessTree: true);
            await server.WaitForExitAsync();
            await Task.WhenAll(output, errors);
        }
    }
}
