using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

using RadzenBlazorTemplate.Data;

namespace RadzenBlazorTemplate.Features.Exports
{
    public partial class ExportRadzenBlazorTemplateController : ExportController
    {
        private readonly RadzenBlazorTemplateContext context;
        private readonly RadzenBlazorTemplateService service;

        public ExportRadzenBlazorTemplateController(RadzenBlazorTemplateContext context, RadzenBlazorTemplateService service)
        {
            this.service = service;
            this.context = context;
        }
    }
}
