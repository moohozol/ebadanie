using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

using MindColors.Data;

namespace MindColors.Features.Exports
{
    public partial class ExportMindColorsController : ExportController
    {
        private readonly MindColorsContext context;
        private readonly MindColorsService service;

        public ExportMindColorsController(MindColorsContext context, MindColorsService service)
        {
            this.service = service;
            this.context = context;
        }
    }
}
