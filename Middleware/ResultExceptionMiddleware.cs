using Ebadanie.Models;

namespace Ebadanie.Middleware;

public sealed class ResultExceptionMiddleware
{
    private readonly RequestDelegate next;
    private readonly ILogger<ResultExceptionMiddleware> logger;

    public ResultExceptionMiddleware(RequestDelegate next, ILogger<ResultExceptionMiddleware> logger)
    {
        this.next = next;
        this.logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (!IsApiRequest(context.Request))
            {
                throw;
            }

            logger.LogError(exception, "Unhandled API exception for {Path}", context.Request.Path);

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(
                Result<object>.Failure("An unexpected error occurred."),
                context.RequestAborted);
        }
    }

    private static bool IsApiRequest(HttpRequest request)
    {
        if (request.GetTypedHeaders().Accept?.Any(value =>
                string.Equals(value.MediaType.Value, "text/html", StringComparison.OrdinalIgnoreCase)) == true)
        {
            return false;
        }

        var path = request.Path;
        return path.StartsWithSegments("/odata", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/Account", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/upload", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/Culture", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/ssrsproxy", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/__ssrsreport", StringComparison.OrdinalIgnoreCase);
    }
}