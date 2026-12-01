using CampusPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.Api.Data;

public sealed class CampusPulseDbContext(DbContextOptions<CampusPulseDbContext> options) : DbContext(options)
{
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseStaffAssignment> CourseStaffAssignments => Set<CourseStaffAssignment>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<LearningActivity> LearningActivities => Set<LearningActivity>();
    public DbSet<EngagementAlert> EngagementAlerts => Set<EngagementAlert>();
    public DbSet<SupportCase> SupportCases => Set<SupportCase>();
    public DbSet<SupportAction> SupportActions => Set<SupportAction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(student => student.Id);
            entity.Property(student => student.StudentNumber).HasMaxLength(20).IsRequired();
            entity.Property(student => student.StudentNumberKey).HasMaxLength(20).IsRequired();
            entity.HasIndex(student => student.StudentNumberKey).IsUnique();
            entity.Property(student => student.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(student => student.LastName).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasKey(course => course.Id);
            entity.Property(course => course.Code).HasMaxLength(20).IsRequired();
            entity.Property(course => course.CodeKey).HasMaxLength(20).IsRequired();
            entity.HasIndex(course => course.CodeKey).IsUnique();
            entity.Property(course => course.Title).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<CourseStaffAssignment>(entity =>
        {
            entity.HasKey(assignment => new { assignment.CourseId, assignment.StaffSubject });
            entity.Property(assignment => assignment.StaffSubject).HasMaxLength(256).IsRequired();
            entity.Property(assignment => assignment.AssignedAtUtc).IsRequired();
            entity.HasIndex(assignment => assignment.StaffSubject);
            entity.HasOne(assignment => assignment.Course)
                .WithMany(course => course.StaffAssignments)
                .HasForeignKey(assignment => assignment.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Enrollment>(entity =>
        {
            entity.HasKey(enrollment => new { enrollment.StudentId, enrollment.CourseId });
            entity.Property(enrollment => enrollment.EnrolledAtUtc).IsRequired();
            entity.HasOne(enrollment => enrollment.Student)
                .WithMany(student => student.Enrollments)
                .HasForeignKey(enrollment => enrollment.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(enrollment => enrollment.Course)
                .WithMany(course => course.Enrollments)
                .HasForeignKey(enrollment => enrollment.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendanceRecord>(entity =>
        {
            entity.HasKey(record => record.Id);
            entity.Property(record => record.SessionDate).IsRequired();
            entity.Property(record => record.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(record => record.RecordedAtUtc).IsRequired();
            entity.HasIndex(record => new { record.StudentId, record.CourseId, record.SessionDate }).IsUnique();
            entity.HasOne(record => record.Enrollment)
                .WithMany()
                .HasForeignKey(record => new { record.StudentId, record.CourseId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LearningActivity>(entity =>
        {
            entity.HasKey(activity => activity.Id);
            entity.Property(activity => activity.ExternalEventId).HasMaxLength(100).IsRequired();
            entity.Property(activity => activity.ActivityType).HasMaxLength(80).IsRequired();
            entity.Property(activity => activity.ResourceTitle).HasMaxLength(200);
            entity.Property(activity => activity.OccurredAtUtc).IsRequired();
            entity.Property(activity => activity.ImportedAtUtc).IsRequired();
            entity.Property(activity => activity.Source).HasMaxLength(40).IsRequired();
            entity.HasIndex(activity => new { activity.CourseId, activity.ExternalEventId }).IsUnique();
            entity.HasIndex(activity => new { activity.CourseId, activity.OccurredAtUtc });
            entity.HasOne(activity => activity.Enrollment)
                .WithMany()
                .HasForeignKey(activity => new { activity.StudentId, activity.CourseId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EngagementAlert>(entity =>
        {
            entity.HasKey(alert => alert.Id);
            entity.Property(alert => alert.RuleCode).HasMaxLength(80).IsRequired();
            entity.Property(alert => alert.Title).HasMaxLength(160).IsRequired();
            entity.Property(alert => alert.Description).HasMaxLength(1000).IsRequired();
            entity.Property(alert => alert.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(alert => alert.TriggeredAtUtc).IsRequired();
            entity.Property(alert => alert.LastEvaluatedAtUtc).IsRequired();
            entity.HasIndex(alert => new { alert.StudentId, alert.CourseId, alert.RuleCode }).IsUnique();
            entity.HasOne(alert => alert.Enrollment)
                .WithMany()
                .HasForeignKey(alert => new { alert.StudentId, alert.CourseId })
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(alert => alert.SupportCase)
                .WithOne(supportCase => supportCase.Alert)
                .HasForeignKey<SupportCase>(supportCase => supportCase.AlertId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SupportCase>(entity =>
        {
            entity.HasKey(supportCase => supportCase.Id);
            entity.Property(supportCase => supportCase.Summary).HasMaxLength(500).IsRequired();
            entity.Property(supportCase => supportCase.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(supportCase => supportCase.CreatedAtUtc).IsRequired();
            entity.Property(supportCase => supportCase.UpdatedAtUtc).IsRequired();
        });

        modelBuilder.Entity<SupportAction>(entity =>
        {
            entity.HasKey(action => action.Id);
            entity.Property(action => action.Note).HasMaxLength(2000).IsRequired();
            entity.Property(action => action.RecordedBySubject).IsRequired();
            entity.Property(action => action.RecordedAtUtc).IsRequired();
            entity.HasOne(action => action.SupportCase)
                .WithMany(supportCase => supportCase.Actions)
                .HasForeignKey(action => action.SupportCaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
