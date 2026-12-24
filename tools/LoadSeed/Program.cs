using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StudentProject.Domain.Entities;
using StudentProject.Domain.ValueObjects;
using StudentProject.Infrastructure.Persistence;
using StudentProject.Infrastructure.Security;

// Load-test seed tool (NOT part of the product / solution build).
// Creates a fresh SQLite DB with dummy teachers/students/videos and
// pre-issued sessions so k6 can measure steady-state authenticated
// throughput without every VU paying a login (and hitting the per-IP
// login rate limiter). Passwords: TeacherPass123 / StudentPass123.
// Usage:
//   LoadSeed --db /tmp/load.db --teachers 50 --students 10000 --videos 5000
//            --iterations 10000 --sessions-students 2000 --out k6/sessions-data.json

var argMap = ParseArgs(args);
string dbPath = Get(argMap, "db", "/tmp/load.db");
int teacherCount = GetInt(argMap, "teachers", 50);
int studentCount = GetInt(argMap, "students", 10000);
int videoCount = GetInt(argMap, "videos", 5000);
int iterations = GetInt(argMap, "iterations", 10000);
int sessionStudents = GetInt(argMap, "sessions-students", 2000);
string outPath = Get(argMap, "out", "k6/sessions-data.json");

if (File.Exists(dbPath)) File.Delete(dbPath);

var options = new DbContextOptionsBuilder<StudentProjectDbContext>()
    .UseSqlite($"Data Source={dbPath}")
    .Options;

var hasher = new PasswordHasher(iterations);
// One hash reused for all seeded users with the same password (seed-only shortcut).
var teacherHash = hasher.Hash("TeacherPass123");
var studentHash = hasher.Hash("StudentPass123");

var stopwatch = System.Diagnostics.Stopwatch.StartNew();
await using var db = new StudentProjectDbContext(options);
await db.Database.EnsureCreatedAsync();

var initializer = new DbInitializer(db, hasher, NullLogger<DbInitializer>.Instance);
await initializer.InitializeAsync(null, null, null);
var grades = await db.Grades.AsNoTracking().ToListAsync();
if (grades.Count != GradeCatalog.All.Count)
    throw new InvalidOperationException($"Expected {GradeCatalog.All.Count} grades, got {grades.Count}.");

var now = DateTime.UtcNow;
var teachers = new List<Teacher>();
for (var i = 1; i <= teacherCount; i++)
{
    teachers.Add(new Teacher
    {
        Id = Guid.NewGuid(),
        FullName = $"Teacher {i}",
        Username = $"teacher{i}",
        UsernameNormalized = $"TEACHER{i}",
        PasswordHash = teacherHash,
        IsActive = true,
        CreatedAt = now
    });
}
db.Teachers.AddRange(teachers);
await db.SaveChangesAsync();
db.ChangeTracker.Clear();

const int batch = 500;
for (var start = 1; start <= studentCount; start += batch)
{
    var end = Math.Min(start + batch - 1, studentCount);
    var rows = new List<Student>();
    for (var i = start; i <= end; i++)
    {
        var grade = grades[(i - 1) % grades.Count];
        var teacher = teachers[(i - 1) % teachers.Count];
        rows.Add(new Student
        {
            Id = Guid.NewGuid(),
            FullName = $"Student {i}",
            Username = $"student{i}",
            UsernameNormalized = $"STUDENT{i}",
            PasswordHash = studentHash,
            TeacherId = teacher.Id,
            GradeId = grade.Id,
            IsActive = true,
            CreatedAt = now
        });
    }
    db.Students.AddRange(rows);
    await db.SaveChangesAsync();
    db.ChangeTracker.Clear();
}

for (var start = 1; start <= videoCount; start += batch)
{
    var end = Math.Min(start + batch - 1, videoCount);
    var rows = new List<Video>();
    for (var i = start; i <= end; i++)
    {
        var grade = grades[(i - 1) % grades.Count];
        var teacher = teachers[(i - 1) % teachers.Count];
        var videoId = $"vid{i:D8}";
        rows.Add(new Video
        {
            Id = Guid.NewGuid(),
            Title = $"Lesson video {i}",
            YouTubeUrl = $"https://www.youtube.com/watch?v={videoId}",
            YouTubeVideoId = videoId,
            TeacherId = teacher.Id,
            GradeId = grade.Id,
            IsActive = true,
            CreatedAt = now
        });
    }
    db.Videos.AddRange(rows);
    await db.SaveChangesAsync();
    db.ChangeTracker.Clear();
}

// Pre-issued sessions: all teachers + first N students.
var sessionRows = new List<object>();
var sessions = new List<Session>();
void AddSession(string username, UserRole role, Guid userId, Guid teacherId)
{
    var token = Base64UrlRandom();
    sessions.Add(new Session
    {
        Id = Guid.NewGuid(),
        TokenHash = HashToken(token),
        CsrfTokenHash = HashToken(Base64UrlRandom()),
        UserRole = role,
        UserId = userId,
        TeacherId = teacherId,
        CreatedAt = now,
        ExpiresAt = now.AddDays(7),
        LastSeenAt = now
    });
    sessionRows.Add(new { username, role = role.ToString(), token });
}

foreach (var t in teachers) AddSession(t.Username, UserRole.Teacher, t.Id, t.Id);
var seededStudents = await db.Students.AsNoTracking()
    .OrderBy(s => s.Username) // lexical order is fine for seeding; selection is by file order in k6
    .ToListAsync();
foreach (var s in seededStudents.Take(sessionStudents))
    AddSession(s.Username, UserRole.Student, s.Id, s.TeacherId);
db.Sessions.AddRange(sessions);
await db.SaveChangesAsync();
db.ChangeTracker.Clear();

var outDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
await File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(sessionRows));

stopwatch.Stop();
Console.WriteLine($"Seeded: teachers={teacherCount} students={studentCount} videos={videoCount} grades={grades.Count}");
Console.WriteLine($"Sessions issued: {sessions.Count} (teachers={teacherCount}, students={sessionStudents}) -> {outPath}");
Console.WriteLine($"DB: {dbPath} ({new FileInfo(dbPath).Length / 1024} KiB), elapsed {stopwatch.Elapsed.TotalSeconds:F1}s");

string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
string Base64UrlRandom()
{
    var bytes = RandomNumberGenerator.GetBytes(32);
    return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
Dictionary<string, string> ParseArgs(string[] argv)
{
    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i + 1 < argv.Length; i++)
        if (argv[i].StartsWith("--", StringComparison.Ordinal)) map[argv[i][2..]] = argv[++i];
    return map;
}
string Get(Dictionary<string, string> map, string key, string fallback) => map.GetValueOrDefault(key, fallback);
int GetInt(Dictionary<string, string> map, string key, int fallback) => map.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n : fallback;
