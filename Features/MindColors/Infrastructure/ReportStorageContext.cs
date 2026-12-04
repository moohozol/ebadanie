using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.MindColors;

public sealed class ReportStorageContext(DbContextOptions<ReportStorageContext> options) : DbContext(options)
{
    public DbSet<StoredSurveyReport> Reports => Set<StoredSurveyReport>();
    public DbSet<PlannedSurvey> PlannedSurveys => Set<PlannedSurvey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<StoredSurveyReport>().ToTable("Reports", "MindColors");
        builder.Entity<StoredSurveyReport>().HasKey(report => report.Id);
        builder.Entity<StoredSurveyReport>().Property(report => report.AccessHash).HasMaxLength(64).IsRequired();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.AccessHash).IsUnique();
        builder.Entity<StoredSurveyReport>().HasIndex(report => report.ExpiresTicks);
        builder.Entity<StoredSurveyReport>().Property(report => report.Payload).IsRequired();
        builder.Entity<PlannedSurvey>().ToTable("PlannedSurveys", "MindColors");
        builder.Entity<PlannedSurvey>().HasKey(invitation => invitation.Id);
        builder.Entity<PlannedSurvey>().Property(invitation => invitation.AdministratorId).HasMaxLength(128).IsRequired();
        builder.Entity<PlannedSurvey>().Property(invitation => invitation.AdministratorName).HasMaxLength(256).IsRequired();
        builder.Entity<PlannedSurvey>().Property(invitation => invitation.Project).HasMaxLength(256).IsRequired();
        builder.Entity<PlannedSurvey>().Property(invitation => invitation.Email).HasMaxLength(254).IsRequired();
        builder.Entity<PlannedSurvey>().Property(invitation => invitation.TokenHash).HasMaxLength(64);
        builder.Entity<PlannedSurvey>().HasIndex(invitation => invitation.TokenHash).IsUnique()
            .HasFilter("[TokenHash] IS NOT NULL");
        builder.Entity<PlannedSurvey>().HasIndex(invitation => invitation.ReportId).IsUnique()
            .HasFilter("[ReportId] IS NOT NULL");
        builder.Entity<PlannedSurvey>().HasOne<StoredSurveyReport>().WithMany()
            .HasForeignKey(invitation => invitation.ReportId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class StoredSurveyReport
{
    public Guid Id { get; set; }
    public string AccessHash { get; set; } = "";
    public long ExpiresTicks { get; set; }
    public byte[] Payload { get; set; } = [];
}
