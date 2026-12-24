using Microsoft.EntityFrameworkCore;
using StudentProject.Domain.Entities;

namespace StudentProject.Infrastructure.Persistence;

public class StudentProjectDbContext : DbContext
{
    public StudentProjectDbContext(DbContextOptions<StudentProjectDbContext> options)
        : base(options)
    {
    }

    public DbSet<Student> Students { get; set; }
    public DbSet<Grade> Grades { get; set; }
    public DbSet<Teacher> Teachers { get; set; }
    public DbSet<Video> Videos { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Student configuration
        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username).HasMaxLength(50).IsRequired();
            entity.Property(e => e.FullName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasOne(e => e.Grade).WithMany(g => g.Students).HasForeignKey(e => e.GradeId);
            entity.HasOne(e => e.Teacher).WithMany(t => t.Students).HasForeignKey(e => e.TeacherId);
        });

        // Grade configuration
        modelBuilder.Entity<Grade>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(20).IsRequired();
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasMany(e => e.Students).WithOne(s => s.Grade).HasForeignKey(s => s.GradeId);
            entity.HasMany(e => e.Videos).WithOne(v => v.Grade).HasForeignKey(v => v.GradeId);
        });

        // Teacher configuration
        modelBuilder.Entity<Teacher>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username).HasMaxLength(50).IsRequired();
            entity.Property(e => e.FullName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasMany(e => e.Students).WithOne(s => s.Teacher).HasForeignKey(s => s.TeacherId);
            entity.HasMany(e => e.Videos).WithOne(v => v.Teacher).HasForeignKey(v => v.TeacherId);
        });

        // Video configuration
        modelBuilder.Entity<Video>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.YouTubeUrl).IsRequired();
            entity.HasOne(e => e.Grade).WithMany(g => g.Videos).HasForeignKey(e => e.GradeId);
            entity.HasOne(e => e.Teacher).WithMany(t => t.Videos).HasForeignKey(e => e.TeacherId);
        });
    }
}