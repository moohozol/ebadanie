#nullable enable

using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Ebadanie.Features.Eval360.Infrastructure;

public sealed record Eval360UserInfo(
    bool IsAuthenticated,
    string UserId,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles);

public interface IEval360UserContext
{
    Task<Eval360UserInfo> GetCurrentUserAsync();
}

public sealed class ClaimsPrincipalEval360UserContext : IEval360UserContext, IDisposable
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private Task<AuthenticationState>? _latestStateTask;

    public ClaimsPrincipalEval360UserContext(AuthenticationStateProvider authenticationStateProvider)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    public async Task<Eval360UserInfo> GetCurrentUserAsync()
    {
        var stateTask = _latestStateTask ?? _authenticationStateProvider.GetAuthenticationStateAsync();
        var state = await stateTask;
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
        {
            return new Eval360UserInfo(false, string.Empty, string.Empty, string.Empty, []);
        }

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("oid")
            ?? user.FindFirstValue("sub")
            ?? user.Identity.Name
            ?? string.Empty;

        var email = user.FindFirstValue(ClaimTypes.Email)
            ?? user.FindFirstValue("preferred_username")
            ?? user.Identity.Name
            ?? string.Empty;

        var displayName = user.FindFirstValue("name")
            ?? user.Identity.Name
            ?? email;

        var roles = user.FindAll(ClaimTypes.Role)
            .Concat(user.FindAll("roles"))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new Eval360UserInfo(true, userId, displayName, email, roles);
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> task)
    {
        _latestStateTask = task;
    }

    public void Dispose()
    {
        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
    }
}
