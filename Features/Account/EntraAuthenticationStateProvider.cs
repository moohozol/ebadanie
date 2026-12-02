using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace Ebadanie.Features.Account;

internal sealed class EntraAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    IConfiguration configuration) : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState, CancellationToken cancellationToken) =>
        Task.FromResult(EntraAuthentication.IsSessionActive(authenticationState.User, configuration, DateTimeOffset.UtcNow));
}
