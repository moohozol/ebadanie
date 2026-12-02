using System.Globalization;
using System.Net;
using Ebadanie.Components;
using Ebadanie.Components.Pages;
using Ebadanie.Middleware;
using Ebadanie.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ebadanie.Tests;

public sealed class ErrorHandlingTests
{
    [Theory]
    [InlineData("pl", "Coś poszło nie tak")]
    [InlineData("en", "Something went wrong")]
    [InlineData("uk", "Щось пішло не так")]
    public async Task BoundaryLogsAndRendersSafeErrorWithoutMenu(string language, string title)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var context = new DefaultHttpContext();
            var errorLogger = new CapturingErrorLogger();
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddLocalization()
                .AddSingleton<IErrorBoundaryLogger>(errorLogger)
                .BuildServiceProvider();
            await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
            RenderFragment errorView = builder =>
            {
                builder.OpenComponent<ErrorView>(0);
                builder.CloseComponent();
            };
            RenderFragment failure = builder =>
            {
                builder.OpenComponent<ThrowingComponent>(0);
                builder.CloseComponent();
            };
            RenderFragment boundary = builder =>
            {
                builder.OpenComponent<ApplicationErrorBoundary>(0);
                builder.AddAttribute(1, "ChildContent", failure);
                builder.AddAttribute(2, "ErrorContent", (RenderFragment<Exception>)(_ => errorView));
                builder.CloseComponent();
            };

            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = context,
                ["ChildContent"] = boundary
            });
            var html = WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<CascadingValue<HttpContext>>(parameters)).ToHtmlString()));

            Assert.Equal(500, context.Response.StatusCode);
            Assert.Contains(title, html);
            Assert.Contains("images/not-found.svg", html);
            Assert.DoesNotContain("private diagnostic detail", html);
            Assert.DoesNotContain("sidebar-navigation", html);
            Assert.Equal("private diagnostic detail", errorLogger.Exception?.Message);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public async Task ApiExceptionReturnsGenericFailure()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/odata/Identity/ApplicationUsers";
        context.Response.Body = new MemoryStream();
        var middleware = new ResultExceptionMiddleware(
            _ => throw new InvalidOperationException("private diagnostic detail"),
            NullLogger<ResultExceptionMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        context.Response.Body.Position = 0;
        var response = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal(500, context.Response.StatusCode);
        Assert.Contains("An unexpected error occurred.", response);
        Assert.DoesNotContain("private diagnostic detail", response);
        Assert.Equal("An unexpected error occurred.", Result<object>.FromException(new Exception("secret")).Error);
    }

    private sealed class CapturingErrorLogger : IErrorBoundaryLogger
    {
        public Exception? Exception { get; private set; }

        public ValueTask LogErrorAsync(Exception exception)
        {
            Exception = exception;
            return ValueTask.CompletedTask;
        }
    }

    public sealed class ThrowingComponent : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            throw new InvalidOperationException("private diagnostic detail");
    }
}
