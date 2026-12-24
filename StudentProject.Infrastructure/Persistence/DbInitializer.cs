using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Domain.Entities;
using StudentProject.Domain.ValueObjects;

namespace StudentProject.Infrastructure.Persistence;

/// <summary>
/// Seeds the 12 fixed grades and bootstraps the single admin from
/// environment variables (Admin:Username / Admin:Password / Admin:FullName).
/// Idempotent: running it twice never creates a second admin.
/// </summary>
public sealed class DbInitializer
{
    private readonly StudentProjectDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(StudentProjectDbContext db, IPasswordHasher passwordHasher, ILogger<DbInitializer> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    public async Task InitializeAsync(string? adminUsername, string? adminPassword, string? adminFullName, CancellationToken cancellationToken = default)
    {
        await _db.Database.EnsureCreatedAsync(cancellationToken);

        var existingGrades = await _db.Grades.Select(g => g.Name).ToListAsync(cancellationToken);
        foreach (var name in GradeCatalog.All)
        {
            if (!existingGrades.Contains(name))
                _db.Grades.Add(new Grade { Id = Guid.NewGuid(), Name = name, IsActive = true });
        }
        await _db.SaveChangesAsync(cancellationToken);

        if (await _db.Admins.AnyAsync(cancellationToken))
            return; // Exactly one admin may ever exist.

        if (string.IsNullOrWhiteSpace(adminUsername) || string.IsNullOrWhiteSpace(adminPassword))
        {
            _logger.LogWarning("No admin exists and Admin:Username/Admin:Password environment variables are not set. Skipping admin bootstrap.");
            return;
        }

        var normalized = UsernameRules.Normalize(adminUsername);
        var takenByTeacher = await _db.Teachers.AnyAsync(t => t.UsernameNormalized == normalized, cancellationToken);
        var takenByStudent = await _db.Students.AnyAsync(s => s.UsernameNormalized == normalized, cancellationToken);
        if (takenByTeacher || takenByStudent)
        {
            _logger.LogWarning("Configured admin username collides with an existing teacher/student username. Skipping admin bootstrap.");
            return;
        }

        _db.Admins.Add(new AdminUser
        {
            Id = Guid.NewGuid(),
            FullName = string.IsNullOrWhiteSpace(adminFullName) ? "Administrator" : adminFullName.Trim(),
            Username = adminUsername.Trim(),
            UsernameNormalized = normalized,
            PasswordHash = _passwordHasher.Hash(adminPassword),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Bootstrapped the single admin account from environment variables.");
    }
}
