using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.Infrastructure;

public sealed class Eval180DbContext(DbContextOptions<Eval180DbContext> options) : DbContext(options)
{
    public const string Schema = "Eval180";

    public DbSet<SupportedLanguage> SupportedLanguages => Set<SupportedLanguage>();
    public DbSet<RatingLevel> RatingLevels => Set<RatingLevel>();
    public DbSet<RatingLevelTranslation> RatingLevelTranslations => Set<RatingLevelTranslation>();
    public DbSet<Competency> Competencies => Set<Competency>();
    public DbSet<CompetencyTranslation> CompetencyTranslations => Set<CompetencyTranslation>();
    public DbSet<Behavior> Behaviors => Set<Behavior>();
    public DbSet<BehaviorTranslation> BehaviorTranslations => Set<BehaviorTranslation>();
    public DbSet<Relation> Relations => Set<Relation>();
    public DbSet<RelationTranslation> RelationTranslations => Set<RelationTranslation>();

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
    }
}
