using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Authorization;

using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate
{
    public class ApplicationAuthenticationStateProvider : AuthenticationStateProvider
    {
        private const string AuthenticationStateKey = "RadzenBlazorTemplate.AuthenticationState";
        private readonly SecurityService securityService;
        private readonly PersistentComponentState persistentComponentState;
        private readonly ILogger<ApplicationAuthenticationStateProvider> logger;
        private ApplicationAuthenticationState authenticationState;

        public ApplicationAuthenticationStateProvider(SecurityService securityService, PersistentComponentState persistentComponentState, ILogger<ApplicationAuthenticationStateProvider> logger)
        {
            this.securityService = securityService;
            this.persistentComponentState = persistentComponentState;
            this.logger = logger;
        }

        public override async Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            var identity = new ClaimsIdentity();

            try
            {
                var state = await GetApplicationAuthenticationStateAsync();

                if (state.IsAuthenticated)
                {
                    identity = new ClaimsIdentity(state.Claims.Select(c => new Claim(c.Type, c.Value)), "RadzenBlazorTemplate");
                }
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Unable to retrieve the current authentication state; using an anonymous identity.");
            }

            var result = new AuthenticationState(new ClaimsPrincipal(identity));

            await securityService.InitializeAsync(result);

            return result;
        }

        private async Task<ApplicationAuthenticationState> GetApplicationAuthenticationStateAsync()
        {
            if (authenticationState == null)
            {
                if (persistentComponentState.TryTakeFromJson<ApplicationAuthenticationState>(AuthenticationStateKey, out var persistedState))
                {
                    authenticationState = persistedState;
                }
                else
                {
                    authenticationState = await securityService.GetAuthenticationStateAsync();

                    persistentComponentState.RegisterOnPersisting(PersistAuthenticationState, RenderMode.InteractiveAuto);
                }
            }

            return authenticationState;
        }

        private Task PersistAuthenticationState()
        {
            if (authenticationState != null)
            {
                persistentComponentState.PersistAsJson(AuthenticationStateKey, authenticationState);
            }

            return Task.CompletedTask;
        }
    }
}