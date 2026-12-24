using Microsoft.EntityFrameworkCore;
using StudentProject.Domain.Entities;

namespace StudentProject.Infrastructure.Persistence;

public class StudentProjectDbContext : DbContext
{
    public StudentProjectDbContext(DbContextOptions<StudentProjectDbContext> options) : base(options) { }

    public DbSet<AdminUser> Admins => Set<AdminUser>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<TeacherYouTubeChannel> YouTubeChannels => Set<TeacherYouTubeChannel>();
    public DbSet<VideoUpload> VideoUploads => Set<VideoUpload>();
    public DbSet<YouTubeOAuthState> YouTubeOAuthStates => Set<YouTubeOAuthState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AdminUser>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsernameNormalized).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.UsernameNormalized).IsUnique();
        });

        modelBuilder.Entity<Teacher>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsernameNormalized).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.UsernameNormalized).IsUnique();
            e.HasMany(x => x.Students).WithOne(s => s.Teacher).HasForeignKey(s => s.TeacherId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Videos).WithOne(v => v.Teacher).HasForeignKey(v => v.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Grade>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasMany(x => x.Students).WithOne(s => s.Grade).HasForeignKey(s => s.GradeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Videos).WithOne(v => v.Grade).HasForeignKey(v => v.GradeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Student>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsernameNormalized).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.UsernameNormalized).IsUnique();
        });

        modelBuilder.Entity<Video>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.YouTubeUrl).HasMaxLength(500).IsRequired();
            e.Property(x => x.YouTubeVideoId).HasMaxLength(32);
        });

        modelBuilder.Entity<Session>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.CsrfTokenHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserRole, x.UserId });
        });

        modelBuilder.Entity<TeacherYouTubeChannel>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TeacherId).IsUnique();
            e.Property(x => x.ChannelId).HasMaxLength(64).IsRequired();
            e.Property(x => x.ChannelTitle).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Teacher).WithOne().HasForeignKey<TeacherYouTubeChannel>(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VideoUpload>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.GradeName).HasMaxLength(20).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.TeacherId);
            e.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<YouTubeOAuthState>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.StateHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.StateHash).IsUnique();
        });
    }
}
