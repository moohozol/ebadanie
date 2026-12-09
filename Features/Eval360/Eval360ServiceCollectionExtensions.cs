using Ebadanie.Features.Eval360.Competencies;
using Ebadanie.Features.Eval360.Departments;
using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Features.Eval360.Invitations;
using Ebadanie.Features.Eval360.Languages;
using Ebadanie.Features.Eval360.Participants;
using Ebadanie.Features.Eval360.Portal;
using Ebadanie.Features.Eval360.RatingLevels;
using Ebadanie.Features.Eval360.Relations;
using Ebadanie.Features.Eval360.Reports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ebadanie.Features.Eval360;

public static class Eval360ServiceCollectionExtensions
{
    public static IServiceCollection AddEval360Module(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        services.Configure<Eval360StorageOptions>(options =>
        {
            configuration.GetSection(Eval360StorageOptions.SectionName).Bind(options);
            if (string.IsNullOrWhiteSpace(options.SeedDataPath))
            {
                options.SeedDataPath = Path.Combine(contentRootPath, "Features", "Eval360", "SeedData");
            }
        });

        services.AddScoped<IEval360DbContextFactory, Eval360SessionDatabase>();
        services.AddScoped<IEval360UserContext, ClaimsPrincipalEval360UserContext>();
        services.AddScoped<LanguageService>();
        services.AddScoped<RatingLevelService>();
        services.AddScoped<CompetencyService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<RelationService>();
        services.AddScoped<ParticipantService>();
        services.AddScoped<ParticipantExcelImporter>();
        services.AddScoped<InvitationService>();
        services.AddScoped<EvaluationSurveyService>();
        services.AddScoped<PaperSurveyPdfService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ReportPdfService>();

        return services;
    }
}
