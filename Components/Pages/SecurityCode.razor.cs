using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Radzen;
using Radzen.Blazor;

namespace RadzenBlazorTemplate.Components.Pages
{
    public partial class SecurityCode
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

        async Task VerifySecurityCode(string code)
        {
            errorVisible = false;

            if (code?.Length == 6)
            {
                try
                {
                    await JSRuntime.InvokeVoidAsync("eval", "document.forms[0].submit()");
                }
                catch (JSException exception)
                {
                    Logger.LogError(exception, "Failed to submit the security code form.");
                    error = L["SecurityCodeSubmitFailed"];
                    errorVisible = true;
                }
            }
        }

        string message;
        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();

            var uri = new Uri(NavigationManager.ToAbsoluteUri(NavigationManager.Uri).ToString());
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            message = L["VerificationCodeSent", query.Get("email")];
        }

        RadzenSecurityCode sc;

        [Inject]
        protected SecurityService Security { get; set; }

        [Inject]
        protected IStringLocalizer<LocalizationResource> L { get; set; }

        [Inject]
        protected ILogger<SecurityCode> Logger { get; set; }

        protected string error;
        protected bool errorVisible;
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (firstRender)
            {
                await sc.FocusAsync();
            }
        }
    }
}
