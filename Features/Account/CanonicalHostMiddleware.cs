namespace Ebadanie.Features.Account;

internal sealed class CanonicalHostMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var isWww = string.Equals(context.Request.Host.Host, "www.ebadanie.com", StringComparison.OrdinalIgnoreCase);
        var isLogin = context.Request.Path.Equals("/Account/Login", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.Equals("/login", StringComparison.OrdinalIgnoreCase);
        if (isWww && (context.User.Identity?.IsAuthenticated != true || isLogin))
        {
            context.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
            context.Response.Headers.Location = "https://ebadanie.com" +
                context.Request.PathBase.ToUriComponent() + context.Request.Path.ToUriComponent() +
                context.Request.QueryString.ToUriComponent();
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            return;
        }

        await next(context);
    }
}
