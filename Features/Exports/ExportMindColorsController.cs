using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

using Ebadanie.Data;

namespace Ebadanie.Features.Exports
{
    public partial class ExportMindColorsController : ExportController
    {
        private readonly EbadanieContext context;
        private readonly EbadanieService service;

        public ExportMindColorsController(EbadanieContext context, EbadanieService service)
        {
            this.service = service;
            this.context = context;
        }
    }
}
