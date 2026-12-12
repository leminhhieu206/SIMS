using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;

namespace SIMS.Persistence.Data;

public class ApplicationDbContext : IdentityDbContext<AppUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<SectionMeeting> SectionMeetings { get; set; }
    public DbSet<CourseSection> CourseSections { get; set; }
    public DbSet<Student> Students { get; set; }
    public DbSet<Faculty> Faculties { get; set; }
    public DbSet<Department> Departments { get; set; }
    public DbSet<Course> Courses { get; set; }
    public DbSet<Enrollment> Enrollments { get; set; }
    public DbSet<Semester> Semesters { get; set; }
    public DbSet<AcademicRecord> AcademicRecords { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<SectionMeeting>(meeting =>
        {
            meeting.Property(m => m.Room).HasMaxLength(50).IsRequired();
            meeting.HasOne(m => m.Section).WithMany(s => s.Meetings).HasForeignKey(m => m.SectionId).OnDelete(DeleteBehavior.Cascade);
            meeting.HasIndex(m => new { m.DayOfWeek, m.StartMinute, m.EndMinute });
            meeting.ToTable(t => t.HasCheckConstraint("CK_SectionMeetings_ValidTime",
                "[DayOfWeek] BETWEEN 1 AND 7 AND [StartMinute] >= 0 AND [EndMinute] <= 1439 AND [StartMinute] < [EndMinute]"));
        });
        builder.Entity<CourseSection>(section =>
        {
            section.Property(s => s.Code).HasMaxLength(50).IsRequired();
            section.HasIndex(s => new { s.SemesterId, s.Code }).IsUnique();
            section.HasAlternateKey(s => new { s.Id, s.CourseId, s.SemesterId });
            section.ToTable(t => t.HasCheckConstraint("CK_CourseSections_Capacity", "[Capacity] > 0 AND [Capacity] <= 1000"));
            section.HasOne(s => s.Course).WithMany().HasForeignKey(s => s.CourseId).OnDelete(DeleteBehavior.Restrict);
            section.HasOne(s => s.Semester).WithMany().HasForeignKey(s => s.SemesterId).OnDelete(DeleteBehavior.Restrict);
            section.HasOne(s => s.Faculty).WithMany().HasForeignKey(s => s.FacultyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Enrollment>().HasOne(e => e.Section).WithMany(s => s.Enrollments)
            .HasForeignKey(e => new { e.SectionId, e.CourseId, e.SemesterId })
            .HasPrincipalKey(s => new { s.Id, s.CourseId, s.SemesterId }).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Enrollment>().HasIndex(e => new { e.StudentId, e.CourseId, e.SemesterId }).IsUnique();

        // Soft delete filter
        builder.Entity<Student>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Faculty>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Course>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Department>().HasQueryFilter(e => !e.IsDeleted);

        // One-to-One User -> Student/Faculty
        builder.Entity<Student>()
            .HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<Faculty>()
            .HasOne(f => f.User)
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Disable cascading deletes on potentially conflicting relationships
        builder.Entity<Enrollment>()
            .HasOne(e => e.Student)
            .WithMany(s => s.Enrollments)
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Enrollment>()
            .HasOne(e => e.Course)
            .WithMany(c => c.Enrollments)
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Enrollment>()
            .HasOne(e => e.Semester)
            .WithMany(s => s.Enrollments)
            .HasForeignKey(e => e.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
            
        builder.Entity<Course>()
            .HasOne(c => c.Department)
            .WithMany(d => d.Courses)
            .HasForeignKey(c => c.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
            
        builder.Entity<Faculty>()
            .HasOne(f => f.Department)
            .WithMany(d => d.Faculties)
            .HasForeignKey(f => f.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
            
        builder.Entity<Student>()
            .HasOne(s => s.Department)
            .WithMany(d => d.Students)
            .HasForeignKey(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
