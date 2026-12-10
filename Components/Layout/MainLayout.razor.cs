using System.Net.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;
using Ebadanie.Features.Account;
using Radzen;
using Radzen.Blazor;

namespace Ebadanie.Components.Layout
{
    public partial class MainLayout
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

        private string LoginUrl => LoginNavigation.GetUrl(NavigationManager);

        private bool sidebarExpanded = true;
        private bool questionnairesExpanded;
        private bool mindColorsExpanded;
        private bool exercisesAndWorkshopsExpanded;
        private bool communicationExpanded;
        private bool Eval360Expanded;
        private bool eval360AdminExpanded;
        private bool eval360RespondentExpanded;
        private bool aboutExpanded;

        void SidebarToggleClick()
        {
            sidebarExpanded = !sidebarExpanded;
        }
    }
}
