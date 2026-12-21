using Microsoft.EntityFrameworkCore;

namespace SkipMaster.Persistence;

public sealed class SkipMasterDbContext(DbContextOptions<SkipMasterDbContext> options) : DbContext(options)
{
    public DbSet<SemesterSessionEntity> SemesterSessions => Set<SemesterSessionEntity>();
    public DbSet<TeacherRuleEntity> TeacherRules => Set<TeacherRuleEntity>();
    public DbSet<SemesterDayEntity> SemesterDays => Set<SemesterDayEntity>();
    public DbSet<SubjectDayEntity> SubjectDays => Set<SubjectDayEntity>();
    public DbSet<HistoryEntryEntity> HistoryEntries => Set<HistoryEntryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SemesterSessionEntity>(entity =>
        {
            entity.ToTable("semester_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.StartedAtUtc).IsRequired();
            entity.HasMany(x => x.TeacherRules)
                .WithOne(x => x.Session)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Days)
                .WithOne(x => x.Session)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeacherRuleEntity>(entity =>
        {
            entity.ToTable("teacher_rules");
            entity.HasKey(x => new { x.SessionId, x.Subject });
        });

        modelBuilder.Entity<SemesterDayEntity>(entity =>
        {
            entity.ToTable("semester_days");
            entity.HasKey(x => new { x.SessionId, x.Day });
            entity.HasMany(x => x.Subjects)
                .WithOne(x => x.SemesterDay)
                .HasForeignKey(x => new { x.SessionId, x.Day })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SubjectDayEntity>(entity =>
        {
            entity.ToTable("subject_days");
            entity.HasKey(x => new { x.SessionId, x.Day, x.Subject });
        });

        modelBuilder.Entity<HistoryEntryEntity>(entity =>
        {
            entity.ToTable("history_entries");
            entity.HasKey(x => new { x.SessionId, x.Day, x.Subject });
            entity.HasIndex(x => new { x.SessionId, x.Subject, x.Day });
        });
    }
}
