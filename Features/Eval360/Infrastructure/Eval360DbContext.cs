using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Infrastructure;

public sealed class Eval360DbContext(DbContextOptions<Eval360DbContext> options) : DbContext(options)
{
    public const string Schema = "Eval360";

    public DbSet<SupportedLanguage> SupportedLanguages => Set<SupportedLanguage>();
    public DbSet<RatingLevel> RatingLevels => Set<RatingLevel>();
    public DbSet<RatingLevelTranslation> RatingLevelTranslations => Set<RatingLevelTranslation>();
    public DbSet<Competency> Competencies => Set<Competency>();
    public DbSet<CompetencyTranslation> CompetencyTranslations => Set<CompetencyTranslation>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<CompetencyDepartment> CompetencyDepartments => Set<CompetencyDepartment>();
    public DbSet<Behavior> Behaviors => Set<Behavior>();
    public DbSet<BehaviorTranslation> BehaviorTranslations => Set<BehaviorTranslation>();
    public DbSet<Relation> Relations => Set<Relation>();
    public DbSet<RelationTranslation> RelationTranslations => Set<RelationTranslation>();
    public DbSet<AssessedParticipant> AssessedParticipants => Set<AssessedParticipant>();
    public DbSet<ParticipantEvaluator> ParticipantEvaluators => Set<ParticipantEvaluator>();
    public DbSet<EvaluatorInvitation> EvaluatorInvitations => Set<EvaluatorInvitation>();
    public DbSet<EvaluationAnswer> EvaluationAnswers => Set<EvaluationAnswer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SupportedLanguage>(entity =>
        {
            entity.ToTable("SupportedLanguages", Schema);
            entity.HasKey(x => x.Code);
            entity.Property(x => x.Code).HasMaxLength(5).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<RatingLevel>(entity =>
        {
            entity.ToTable("RatingLevels", Schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind)
                .HasConversion<int>()
                .HasDefaultValue(RatingLevelKind.Standard);
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<RatingLevelTranslation>(entity =>
        {
            entity.ToTable("RatingLevelTranslations", Schema);
            entity.HasKey(x => new { x.RatingLevelId, x.LanguageCode });
            entity.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            entity.Property(x => x.Label).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);

            entity.HasOne(x => x.RatingLevel)
                .WithMany(x => x.Translations)
                .HasForeignKey(x => x.RatingLevelId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<SupportedLanguage>()
                .WithMany()
                .HasForeignKey(x => x.LanguageCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Competency>(entity =>
        {
            entity.ToTable("Competencies", Schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type)
                .HasConversion<int>()
                .HasDefaultValue(CompetencyType.Other);
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.ToTable("Departments", Schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<CompetencyDepartment>(entity =>
        {
            entity.ToTable("CompetencyDepartments", Schema);
            entity.HasKey(x => new { x.CompetencyId, x.DepartmentId });
            entity.HasQueryFilter(x => !x.Competency.IsDeleted && !x.Department.IsDeleted);

            entity.HasOne(x => x.Competency)
                .WithMany(x => x.CompetencyDepartments)
                .HasForeignKey(x => x.CompetencyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Department)
                .WithMany(x => x.CompetencyDepartments)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CompetencyTranslation>(entity =>
        {
            entity.ToTable("CompetencyTranslations", Schema);
            entity.HasKey(x => new { x.CompetencyId, x.LanguageCode });
            entity.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(250).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);

            entity.HasOne(x => x.Competency)
                .WithMany(x => x.Translations)
                .HasForeignKey(x => x.CompetencyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<SupportedLanguage>()
                .WithMany()
                .HasForeignKey(x => x.LanguageCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Behavior>(entity =>
        {
            entity.ToTable("Behaviors", Schema);
            entity.HasKey(x => x.Id);
            entity.HasQueryFilter(x => !x.IsDeleted);

            entity.HasOne(x => x.Competency)
                .WithMany(x => x.Behaviors)
                .HasForeignKey(x => x.CompetencyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BehaviorTranslation>(entity =>
        {
            entity.ToTable("BehaviorTranslations", Schema);
            entity.HasKey(x => new { x.BehaviorId, x.LanguageCode });
            entity.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();

            entity.HasOne(x => x.Behavior)
                .WithMany(x => x.Translations)
                .HasForeignKey(x => x.BehaviorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<SupportedLanguage>()
                .WithMany()
                .HasForeignKey(x => x.LanguageCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Relation>(entity =>
        {
            entity.ToTable("Relations", Schema);
            entity.HasKey(x => x.Id);
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<RelationTranslation>(entity =>
        {
            entity.ToTable("RelationTranslations", Schema);
            entity.HasKey(x => new { x.RelationId, x.LanguageCode });
            entity.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);

            entity.HasOne(x => x.Relation)
                .WithMany(x => x.Translations)
                .HasForeignKey(x => x.RelationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<SupportedLanguage>()
                .WithMany()
                .HasForeignKey(x => x.LanguageCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssessedParticipant>(entity =>
        {
            entity.ToTable("AssessedParticipants", Schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(254);
            entity.Property(x => x.Department).HasMaxLength(150);
            entity.Property(x => x.Position).HasMaxLength(150);
            entity.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<ParticipantEvaluator>(entity =>
        {
            entity.ToTable("ParticipantEvaluators", Schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EvaluatorName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.EvaluatorEmail).HasMaxLength(254);
            entity.Property(x => x.StrengthsComment).HasMaxLength(2000);
            entity.Property(x => x.DevelopmentAreasComment).HasMaxLength(2000);
            entity.Property(x => x.Status)
                .HasConversion<int>()
                .HasDefaultValue(Eval360SurveyStatus.Pending);
            entity.HasQueryFilter(x => !x.IsDeleted);

            entity.HasOne(x => x.AssessedParticipant)
                .WithMany(x => x.Evaluators)
                .HasForeignKey(x => x.AssessedParticipantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Relation)
                .WithMany()
                .HasForeignKey(x => x.RelationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EvaluatorInvitation>(entity =>
        {
            entity.ToTable("EvaluatorInvitations", Schema);
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.AccessCode).IsUnique();
            entity.Property(x => x.EvaluatorName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.EvaluatorEmail).HasMaxLength(254);
        });

        modelBuilder.Entity<EvaluationAnswer>(entity =>
        {
            entity.ToTable("EvaluationAnswers", Schema);
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ParticipantEvaluatorId, x.BehaviorId }).IsUnique();
            entity.HasQueryFilter(x => !x.ParticipantEvaluator.IsDeleted);

            entity.HasOne(x => x.ParticipantEvaluator)
                .WithMany(p => p.Answers)
                .HasForeignKey(x => x.ParticipantEvaluatorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Behavior)
                .WithMany()
                .HasForeignKey(x => x.BehaviorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.RatingLevel)
                .WithMany()
                .HasForeignKey(x => x.RatingLevelId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
