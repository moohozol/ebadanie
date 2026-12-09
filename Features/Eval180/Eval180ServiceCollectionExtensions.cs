using Ebadanie.Features.Eval180.Competencies;
using Ebadanie.Features.Eval180.Departments;
using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Features.Eval180.Participants;
using Ebadanie.Features.Eval180.RatingLevels;
using Ebadanie.Features.Eval180.Relations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ebadanie.Features.Eval180;

public static class Eval180ServiceCollectionExtensions
{
    public static IServiceCollection AddEval180Module(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        services.Configure<Eval180StorageOptions>(options =>
        {
            configuration.GetSection(Eval180StorageOptions.SectionName).Bind(options);
            if (string.IsNullOrWhiteSpace(options.SeedDataPath))
            {
                options.SeedDataPath = Path.Combine(contentRootPath, "Features", "Eval180", "SeedData");
            }
        });

        services.AddScoped<IEval180DbContextFactory, Eval180SessionDatabase>();
        services.AddScoped<IEval180UserContext, ClaimsPrincipalEval180UserContext>();
        services.AddScoped<LanguageService>();
        services.AddScoped<RatingLevelService>();
        services.AddScoped<CompetencyService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<RelationService>();
        services.AddScoped<ParticipantService>();
        services.AddScoped<ParticipantExcelImporter>();

        return services;
    }
}
