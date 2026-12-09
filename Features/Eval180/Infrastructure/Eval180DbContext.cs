using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.Infrastructure;

public sealed class Eval180DbContext(DbContextOptions<Eval180DbContext> options) : DbContext(options)
{
    public const string Schema = "Eval180";

    public DbSet<SupportedLanguage> SupportedLanguages => Set<SupportedLanguage>();
    public DbSet<RatingLevel> RatingLevels => Set<RatingLevel>();
    public DbSet<RatingLevelTranslation> RatingLevelTranslations => Set<RatingLevelTranslation>();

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
    }
}
