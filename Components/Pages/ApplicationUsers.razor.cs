using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Radzen;
using Radzen.Blazor;
using Ebadanie.Models;

namespace Ebadanie.Components.Pages
{
    public partial class ApplicationUsers
    {
        [Inject]
        protected IJSRuntime JSRuntime { get; set; }

        [Inject]
        protected NavigationManager NavigationManager { get; set; }

        [Inject]
        protected DialogService DialogService { get; set; }

        [Inject]
        protected TooltipService TooltipService { get; set; }

        [Inject]
        protected ContextMenuService ContextMenuService { get; set; }

        [Inject]
        protected NotificationService NotificationService { get; set; }

        protected IEnumerable<Ebadanie.Models.ApplicationUser> users;
        protected RadzenDataGrid<Ebadanie.Models.ApplicationUser> grid0;
        protected string error;
        protected bool errorVisible;

        [Inject]
        protected SecurityService Security { get; set; }

        [Inject]
        protected IStringLocalizer<LocalizationResource> L { get; set; }

        protected override async Task OnInitializedAsync()
        {
            users = await Security.GetUsers();
        }

        protected async Task AddClick()
        {
            await DialogService.OpenAsync<AddApplicationUser>(L["AddApplicationUser"]);

            users = await Security.GetUsers();
        }

        protected async Task RowSelect(Ebadanie.Models.ApplicationUser user)
        {
            await DialogService.OpenAsync<EditApplicationUser>(L["EditApplicationUser"], new Dictionary<string, object>{ {"Id", user.Id} });

            users = await Security.GetUsers();
        }

        protected async Task DeleteClick(Ebadanie.Models.ApplicationUser user)
        {
            try
            {
                if (await DialogService.Confirm(L["DeleteUserConfirmation"]) == true)
                {
                    await Security.DeleteUser($"{user.Id}");

                    users = await Security.GetUsers();
                }
            }
            catch (HttpRequestException ex) when (ex.StatusCode is >= System.Net.HttpStatusCode.BadRequest and < System.Net.HttpStatusCode.InternalServerError)
            {
                errorVisible = true;
                error = L["RequestRejected"];
            }
        }
    }
}