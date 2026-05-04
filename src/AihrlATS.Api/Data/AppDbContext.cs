using AihrlATS.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AihrlATS.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<ApplicationNote> ApplicationNotes => Set<ApplicationNote>();
    public DbSet<StageHistory> StageHistories => Set<StageHistory>();
    public DbSet<ApplicationScore> ApplicationScores => Set<ApplicationScore>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── TeamMember ──────────────────────────────────────────────────────
        modelBuilder.Entity<TeamMember>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(200);
            e.Property(x => x.Email).IsRequired().HasMaxLength(200);
            e.Property(x => x.Role).IsRequired().HasMaxLength(50);
            e.HasIndex(x => x.Email).IsUnique();
        });

        // ── Job ─────────────────────────────────────────────────────────────
        modelBuilder.Entity<Job>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).IsRequired().HasMaxLength(300);
            e.Property(x => x.Status).IsRequired().HasMaxLength(20);
            e.HasIndex(x => x.Status);  // queried frequently
        });

        // ── Application ─────────────────────────────────────────────────────
        modelBuilder.Entity<Application>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CandidateName).IsRequired().HasMaxLength(200);
            e.Property(x => x.CandidateEmail).IsRequired().HasMaxLength(200);
            e.Property(x => x.Stage).IsRequired().HasMaxLength(20);

            // Prevent same candidate applying to same job twice
            e.HasIndex(x => new { x.JobId, x.CandidateEmail }).IsUnique();

            e.HasIndex(x => new { x.JobId, x.Stage }); // filtered by stage

            e.HasOne(x => x.Job)
             .WithMany(x => x.Applications)
             .HasForeignKey(x => x.JobId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── ApplicationNote ─────────────────────────────────────────────────
        modelBuilder.Entity<ApplicationNote>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).IsRequired().HasMaxLength(50);
            e.Property(x => x.Description).IsRequired();

            e.HasIndex(x => x.ApplicationId); // queried by application_id

            e.HasOne(x => x.Application)
             .WithMany(x => x.Notes)
             .HasForeignKey(x => x.ApplicationId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.CreatedBy)
             .WithMany(x => x.Notes)
             .HasForeignKey(x => x.CreatedById)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── StageHistory ────────────────────────────────────────────────────
        modelBuilder.Entity<StageHistory>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FromStage).IsRequired().HasMaxLength(20);
            e.Property(x => x.ToStage).IsRequired().HasMaxLength(20);

            e.HasIndex(x => x.ApplicationId); // queried by application_id

            e.HasOne(x => x.Application)
             .WithMany(x => x.StageHistories)
             .HasForeignKey(x => x.ApplicationId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.ChangedBy)
             .WithMany(x => x.StageChanges)
             .HasForeignKey(x => x.ChangedById)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── ApplicationScore ────────────────────────────────────────────────
        modelBuilder.Entity<ApplicationScore>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Dimension).IsRequired().HasMaxLength(50);

            // One score per dimension per application (unique constraint)
            e.HasIndex(x => new { x.ApplicationId, x.Dimension }).IsUnique();

            e.HasOne(x => x.Application)
             .WithMany(x => x.Scores)
             .HasForeignKey(x => x.ApplicationId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.SetBy)
             .WithMany(x => x.Scores)
             .HasForeignKey(x => x.SetById)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Notification ────────────────────────────────────────────────────
        modelBuilder.Entity<Notification>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).IsRequired().HasMaxLength(50);
        });

        // ── Seed Data ───────────────────────────────────────────────────────
        modelBuilder.Entity<TeamMember>().HasData(
            new TeamMember
            {
                Id = new Guid("11111111-1111-1111-1111-111111111111"),
                Name = "Alice Recruiter",
                Email = "alice@aihrly.com",
                Role = "recruiter"
            },
            new TeamMember
            {
                Id = new Guid("22222222-2222-2222-2222-222222222222"),
                Name = "Bob Manager",
                Email = "bob@aihrly.com",
                Role = "hiring_manager"
            },
            new TeamMember
            {
                Id = new Guid("33333333-3333-3333-3333-333333333333"),
                Name = "Carol Recruiter",
                Email = "carol@aihrly.com",
                Role = "recruiter"
            }
        );
    }
}
