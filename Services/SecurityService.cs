using System;
using System.Web;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Authorization;

using Radzen;

using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate
{
    public partial class SecurityService
    {
        private const string UserStateKey = "RadzenBlazorTemplate.ApplicationUser";
        private readonly HttpClient httpClient;
        private readonly Uri baseUri;
        private readonly NavigationManager navigationManager;
        private readonly PersistentComponentState persistentComponentState;

        public ApplicationUser User { get; private set; } = new ApplicationUser { Name = "Anonymous" };
        public ClaimsPrincipal Principal { get; private set; }

        public SecurityService(NavigationManager navigationManager, IHttpClientFactory factory, PersistentComponentState persistentComponentState)
        {
            this.baseUri = new Uri($"{navigationManager.BaseUri}odata/Identity/");
            this.httpClient = factory.CreateClient("RadzenBlazorTemplate");
            this.navigationManager = navigationManager;
            this.persistentComponentState = persistentComponentState;
        }

        public bool IsInRole(params string[] roles)
        {
#if DEBUG
            if (User.Name == "admin")
            {
                return true;
            }
#endif

            if (roles.Contains("Everybody"))
            {
                return true;
            }

            if (!IsAuthenticated())
            {
                return false;
            }

            if (roles.Contains("Authenticated"))
            {
                return true;
            }

            return roles.Any(role => Principal.IsInRole(role));
        }

        public bool IsAuthenticated()
        {
            return Principal?.Identity.IsAuthenticated == true;
        }

        public async Task<bool> InitializeAsync(AuthenticationState result)
        {
            Principal = result.User;
#if DEBUG
            if (Principal.Identity.Name == "admin")
            {
                User = new ApplicationUser { Name = "Admin" };

                return true;
            }
#endif
            var userId = Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId != null && User?.Id != userId)
            {
                if (persistentComponentState.TryTakeFromJson<ApplicationUser>(UserStateKey, out var persistedUser))
                {
                    User = persistedUser;
                }
                if (User?.Id != userId)
                {
                    User = await GetUserById(userId);
                    persistentComponentState.RegisterOnPersisting(PersistUser, RenderMode.InteractiveAuto);
                }

            }

            return IsAuthenticated();
        }

        private Task PersistUser()
        {
            if (User != null)
            {
                persistentComponentState.PersistAsJson(UserStateKey, User);
            }

            return Task.CompletedTask;
        }

        public async Task<ApplicationAuthenticationState> GetAuthenticationStateAsync()
        {
            var uri =  new Uri($"{navigationManager.BaseUri}Account/CurrentUser");

            var response = await httpClient.SendAsync(new HttpRequestMessage(HttpMethod.Post, uri));

            return await ReadResponseAsync<ApplicationAuthenticationState>(response);
        }

        public void Logout()
        {
            navigationManager.NavigateTo("Account/Logout", true);
        }

        public void Login()
        {
            navigationManager.NavigateTo("Login", true);
        }

        public async Task<IEnumerable<ApplicationRole>> GetRoles()
        {
            var uri = new Uri(baseUri, $"ApplicationRoles");

            uri = uri.GetODataUri();

            var response = await httpClient.GetAsync(uri);

            var result = await ReadResponseAsync<ODataServiceResult<ApplicationRole>>(response);

            return result.Value;
        }

        public async Task<ApplicationRole> CreateRole(ApplicationRole role)
        {
            var uri = new Uri(baseUri, $"ApplicationRoles");

            var content = new StringContent(ODataJsonSerializer.Serialize(role), Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync(uri, content);

            return await ReadResponseAsync<ApplicationRole>(response);
        }

        public async Task<HttpResponseMessage> DeleteRole(string id)
        {
            var uri = new Uri(baseUri, $"ApplicationRoles('{id}')");

            var response = await httpClient.DeleteAsync(uri);
            await EnsureSuccessAsync(response);
            return response;
        }

        public async Task<IEnumerable<ApplicationUser>> GetUsers()
        {
            var uri = new Uri(baseUri, $"ApplicationUsers");


            uri = uri.GetODataUri();

            var response = await httpClient.GetAsync(uri);

            var result = await ReadResponseAsync<ODataServiceResult<ApplicationUser>>(response);

            return result.Value;
        }

        public async Task<ApplicationUser> CreateUser(ApplicationUser user)
        {
            var uri = new Uri(baseUri, $"ApplicationUsers");

            var content = new StringContent(JsonSerializer.Serialize(user), Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync(uri, content);

            return await ReadResponseAsync<ApplicationUser>(response);
        }

        public async Task<HttpResponseMessage> DeleteUser(string id)
        {
            var uri = new Uri(baseUri, $"ApplicationUsers('{id}')");

            var response = await httpClient.DeleteAsync(uri);
            await EnsureSuccessAsync(response);
            return response;
        }

        public async Task<ApplicationUser> GetUserById(string id)
        {
            var uri = new Uri(baseUri, $"ApplicationUsers('{id}')?$expand=Roles");

            var response = await httpClient.GetAsync(uri);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            return await ReadResponseAsync<ApplicationUser>(response);
        }

        public async Task<ApplicationUser> UpdateUser(string id, ApplicationUser user)
        {
            var uri = new Uri(baseUri, $"ApplicationUsers('{id}')");

            var httpRequestMessage = new HttpRequestMessage(HttpMethod.Patch, uri)
            {
                Content = new StringContent(JsonSerializer.Serialize(user), Encoding.UTF8, "application/json")
            };

            var response = await httpClient.SendAsync(httpRequestMessage);

            return await ReadResponseAsync<ApplicationUser>(response);
        }
        public async Task ChangePassword(string oldPassword, string newPassword)
        {
            var uri =  new Uri($"{navigationManager.BaseUri}Account/ChangePassword");

            var content = new FormUrlEncodedContent(new Dictionary<string, string> {
                { "oldPassword", oldPassword },
                { "newPassword", newPassword }
            });

            var response = await httpClient.PostAsync(uri, content);

            await EnsureSuccessAsync(response);
        }

        public async Task Register(string userName, string password)
        {
            var uri =  new Uri($"{navigationManager.BaseUri}Account/Register");

            var content = new FormUrlEncodedContent(new Dictionary<string, string> {
                { "userName", userName },
                { "password", password }
            });

            var response = await httpClient.PostAsync(uri, content);

            await EnsureSuccessAsync(response);
        }

        public async Task ResetPassword(string userName)
        {
            var uri =  new Uri($"{navigationManager.BaseUri}Account/ResetPassword");

            var content = new FormUrlEncodedContent(new Dictionary<string, string> {
                { "userName", userName }
            });

            var response = await httpClient.PostAsync(uri, content);

            await EnsureSuccessAsync(response);
        }

        private static async Task<T> ReadResponseAsync<T>(HttpResponseMessage response)
        {
            await EnsureSuccessAsync(response);
            return await response.ReadAsync<T>();
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var message = GetErrorMessage(responseBody, response.ReasonPhrase);
            throw new HttpRequestException(message, null, response.StatusCode);
        }

        private static string GetErrorMessage(string responseBody, string fallbackMessage)
        {
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                return string.IsNullOrWhiteSpace(fallbackMessage) ? "The request failed." : fallbackMessage;
            }

            try
            {
                using var document = JsonDocument.Parse(responseBody);
                var root = document.RootElement;

                if (root.ValueKind == JsonValueKind.String)
                {
                    return root.GetString() ?? responseBody;
                }

                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetErrorMessage(root, out var errorMessage))
                    {
                        return errorMessage;
                    }
                }
            }
            catch (JsonException)
            {
            }

            return responseBody;
        }

        private static bool TryGetErrorMessage(JsonElement element, out string message)
        {
            if ((element.TryGetProperty("Error", out var error) || element.TryGetProperty("error", out error)) &&
                error.ValueKind == JsonValueKind.String)
            {
                message = error.GetString();
                return !string.IsNullOrWhiteSpace(message);
            }

            if (element.TryGetProperty("error", out error) && error.ValueKind == JsonValueKind.Object &&
                error.TryGetProperty("message", out var nestedMessage) && nestedMessage.ValueKind == JsonValueKind.String)
            {
                message = nestedMessage.GetString();
                return !string.IsNullOrWhiteSpace(message);
            }

            if (element.TryGetProperty("message", out var directMessage) && directMessage.ValueKind == JsonValueKind.String)
            {
                message = directMessage.GetString();
                return !string.IsNullOrWhiteSpace(message);
            }

            message = null;
            return false;
        }
    }
}