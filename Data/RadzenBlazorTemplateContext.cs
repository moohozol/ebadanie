using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace RadzenBlazorTemplate.Data
{
    public partial class RadzenBlazorTemplateContext : DbContext
    {
        public RadzenBlazorTemplateContext()
        {
        }

        public RadzenBlazorTemplateContext(DbContextOptions<RadzenBlazorTemplateContext> options) : base(options)
        {
        }

        partial void OnModelBuilding(ModelBuilder builder);

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            this.OnModelBuilding(builder);
        }
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Conventions.Add(_ => new BlankTriggerAddingConvention());
        }
    }
}