using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.MindColors;

public sealed class ReportStorageContext(DbContextOptions<ReportStorageContext> options) : DbContext(options)
{
    public DbSet<StoredSurveyReport> Reports => Set<StoredSurveyReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<StoredSurveyReport>().ToTable("Reports", "MindColors");
        builder.Entity<StoredSurveyReport>().HasKey(report => report.Id);
        builder.Entity<StoredSurveyReport>().Property(report => report.AccessHash).HasMaxLength(64).IsRequired();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.AccessHash).IsUnique();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.ExpiresTicks);
        builder.Entity<StoredSurveyReport>().Property(report => report.Payload).IsRequired();
    }
}

public sealed class StoredSurveyReport
{
    public Guid Id { get; set; }
    public string AccessHash { get; set; } = "";
    public long ExpiresTicks { get; set; }
    public byte[] Payload { get; set; } = [];
}
