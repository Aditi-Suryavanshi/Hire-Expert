using HireExpert.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<CandidateProfile> CandidateProfiles => Set<CandidateProfile>();
    public DbSet<RecruiterProfile> RecruiterProfiles => Set<RecruiterProfile>();
    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();
    public DbSet<JobCategory> JobCategories => Set<JobCategory>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<Resume> Resumes => Set<Resume>();
    public DbSet<SavedJob> SavedJobs => Set<SavedJob>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Interview> Interviews => Set<Interview>();
    public DbSet<CandidateEducation> CandidateEducations => Set<CandidateEducation>();
    public DbSet<CandidateExperience> CandidateExperiences => Set<CandidateExperience>();
    public DbSet<CandidateSkill> CandidateSkills => Set<CandidateSkill>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<AdminLog> AdminLogs => Set<AdminLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // One-to-One: ApplicationUser <-> CandidateProfile
        builder.Entity<CandidateProfile>()
            .HasIndex(c => c.UserId)
            .IsUnique();

        builder.Entity<CandidateProfile>()
            .HasOne(c => c.User)
            .WithOne(u => u.CandidateProfile)
            .HasForeignKey<CandidateProfile>(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-One: ApplicationUser <-> RecruiterProfile
        builder.Entity<RecruiterProfile>()
            .HasIndex(r => r.UserId)
            .IsUnique();

        builder.Entity<RecruiterProfile>()
            .HasOne(r => r.User)
            .WithOne(u => u.RecruiterProfile)
            .HasForeignKey<RecruiterProfile>(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-One: RecruiterProfile <-> CompanyProfile
        builder.Entity<CompanyProfile>()
            .HasIndex(c => c.RecruiterProfileId)
            .IsUnique();

        builder.Entity<CompanyProfile>()
            .HasOne(c => c.RecruiterProfile)
            .WithOne(r => r.CompanyProfile)
            .HasForeignKey<CompanyProfile>(c => c.RecruiterProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Unique JobCategory Name
        builder.Entity<JobCategory>()
            .HasIndex(c => c.Name)
            .IsUnique();

        // Job relationships — restrict cascading deletes to avoid multiple cascade paths in SQL Server
        builder.Entity<Job>()
            .HasOne(j => j.RecruiterProfile)
            .WithMany(r => r.Jobs)
            .HasForeignKey(j => j.RecruiterProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Job>()
            .HasOne(j => j.CompanyProfile)
            .WithMany(c => c.Jobs)
            .HasForeignKey(j => j.CompanyProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Job>()
            .HasOne(j => j.Category)
            .WithMany(c => c.Jobs)
            .HasForeignKey(j => j.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Job>()
            .HasIndex(j => new { j.Status, j.IsActive, j.ApplicationDeadlineUtc });

        builder.Entity<Job>()
            .HasIndex(j => j.City);

        builder.Entity<Job>()
            .HasIndex(j => j.Title);

        // Application: unique per (JobId, CandidateProfileId) to prevent duplicate applications
        builder.Entity<Application>()
            .HasIndex(a => new { a.JobId, a.CandidateProfileId })
            .IsUnique();

        builder.Entity<Application>()
            .HasOne(a => a.Job)
            .WithMany(j => j.Applications)
            .HasForeignKey(a => a.JobId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Application>()
            .HasOne(a => a.CandidateProfile)
            .WithMany(c => c.Applications)
            .HasForeignKey(a => a.CandidateProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Application>()
            .HasOne(a => a.Resume)
            .WithMany(r => r.Applications)
            .HasForeignKey(a => a.ResumeId)
            .OnDelete(DeleteBehavior.SetNull);

        // SavedJob: unique per (CandidateProfileId, JobId)
        builder.Entity<SavedJob>()
            .HasIndex(s => new { s.CandidateProfileId, s.JobId })
            .IsUnique();

        builder.Entity<SavedJob>()
            .HasOne(s => s.Job)
            .WithMany(j => j.SavedJobs)
            .HasForeignKey(s => s.JobId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<SavedJob>()
            .HasOne(s => s.CandidateProfile)
            .WithMany(c => c.SavedJobs)
            .HasForeignKey(s => s.CandidateProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        // Resume -> CandidateProfile
        builder.Entity<Resume>()
            .HasOne(r => r.CandidateProfile)
            .WithMany(c => c.Resumes)
            .HasForeignKey(r => r.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        // Candidate details -> CandidateProfile
        builder.Entity<CandidateEducation>()
            .HasOne(e => e.CandidateProfile)
            .WithMany(c => c.Educations)
            .HasForeignKey(e => e.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<CandidateExperience>()
            .HasOne(e => e.CandidateProfile)
            .WithMany(c => c.Experiences)
            .HasForeignKey(e => e.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<CandidateSkill>()
            .HasOne(s => s.CandidateProfile)
            .WithMany(c => c.Skills)
            .HasForeignKey(s => s.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<CandidateSkill>()
            .HasIndex(s => new { s.CandidateProfileId, s.SkillName })
            .IsUnique();

        // Interview -> Application
        builder.Entity<Interview>()
            .HasOne(i => i.Application)
            .WithMany(a => a.Interviews)
            .HasForeignKey(i => i.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        // Notification -> User
        builder.Entity<Notification>()
            .HasOne(n => n.User)
            .WithMany(u => u.Notifications)
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Notification>()
            .HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAtUtc });

        // AdminLog -> AdminUser
        builder.Entity<AdminLog>()
            .HasOne(l => l.AdminUser)
            .WithMany(u => u.AdminLogs)
            .HasForeignKey(l => l.AdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<AdminLog>()
            .HasIndex(l => l.CreatedAtUtc);

        builder.Entity<ContactMessage>()
            .HasIndex(m => new { m.Status, m.CreatedAtUtc });
    }
}
