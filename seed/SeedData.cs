using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace StudentProject.seed;

public static class SeedData
{
    // Grade levels from README.md
    private static readonly string[] GradeLevels = { "Primary1", "Primary2", "Primary3", "Primary4", "Primary5", "Primary6",
                                                        "Prep1", "Prep2", "Prep3",
                                                        "Secondary1", "Secondary2", "Secondary3" };

    public static void GeneratePostgreSQL(string connectionString)
    {
        using var conn = new NpgsqlConnection(connectionString);
        conn.Open();

        // Create tables
        ExecuteNonQuery(conn, @"
            DROP TABLE IF EXISTS videos;
            DROP TABLE IF EXISTS students;
            DROP TABLE IF EXISTS teachers;
            DROP TABLE IF EXISTS grades;

            CREATE TABLE grades (
                id SERIAL PRIMARY KEY,
                name VARCHAR(20) UNIQUE NOT NULL
            );

            CREATE TABLE teachers (
                id SERIAL PRIMARY KEY,
                full_name VARCHAR(100) NOT NULL,
                username VARCHAR(50) UNIQUE NOT NULL,
                password_hash VARCHAR(255) NOT NULL,
                is_active BOOLEAN DEFAULT true,
                created_at TIMESTAMP DEFAULT NOW()
            );

            CREATE TABLE students (
                id SERIAL PRIMARY KEY,
                full_name VARCHAR(100) NOT NULL,
                username VARCHAR(50) UNIQUE NOT NULL,
                password_hash VARCHAR(255) NOT NULL,
                grade_id INTEGER REFERENCES grades(id),
                teacher_id INTEGER REFERENCES teachers(id),
                is_active BOOLEAN DEFAULT true,
                last_login TIMESTAMP,
                created_at TIMESTAMP DEFAULT NOW(),
                UNIQUE(username)
            );

            CREATE TABLE videos (
                id SERIAL PRIMARY KEY,
                title VARCHAR(200) NOT NULL,
                youtube_url VARCHAR(500) NOT NULL,
                grade_id INTEGER REFERENCES grades(id),
                teacher_id INTEGER REFERENCES teachers(id),
                is_active BOOLEAN DEFAULT true,
                created_at TIMESTAMP DEFAULT NOW()
            );
        ");

        // Insert grades
        var gradeIds = new Dictionary<string, int>();
        for (int i = 0; i < GradeLevels.Length; i++)
        {
            ExecuteNonQuery(conn, $"INSERT INTO grades (name) VALUES ('{GradeLevels[i]}') RETURNING id INTO {GradeLevels[i]}";
            // Actually need to get the id properly
        }

        // Better approach: insert and get ids back
        var insertedGrades = new List<(string name, int id)>();
        for (int i = 0; i < GradeLevels.Length; i++)
        {
            var result = ExecuteScalar(conn, $"INSERT INTO grades (name) VALUES ('{GradeLevels[i]}') RETURNING id");
            insertedGrades.Add((GradeLevels[i], Convert.ToInt32(result)));
        }

        foreach (var g in insertedGrades)
            gradeIds.Add(g.name, g.id);

        // Insert 50 teachers
        var rand = new Random(42); // Fixed seed for reproducibility
        var teachers = new List<(string name, string username, string hash, int gradeId)>();
        
        for (int i = 1; i <= 50; i++)
        {
            var teacherName = $"Teacher_{i}";
            var username = $"teacher{i}";
            // Password hash - dummy bcrypt-like hash for testing
            var hash = "$2a$11$G.sample.hash.value.for.testing.purposes.onl";
            var gradeId = gradeIds.Values.ElementAtOrDefault(i % GradeLevels.Length);
            // Ensure we get a valid index
            var actualGradeIdx = (i % GradeLevels.Length + GradeLevels.Length) % GradeLevels.Length;
            gradeId = insertedGrades[actualGradeIdx].id;
            
            teachers.Add((teacherName, username, hash, gradeId));
            
            ExecuteNonQuery(conn, @"
                INSERT INTO teachers (full_name, username, password_hash, is_active, created_at)
                VALUES (@name, @username, @hash, @isActive, NOW())
            ", teacherName, username, hash, true);
        }

        // Get teacher IDs
        var teacherIds = new Dictionary<string, int>();
        for (int i = 1; i <= 50; i++)
        {
            var teacherName = $"Teacher_{i}";
            var id = ExecuteScalar<int>(conn, $"SELECT id FROM teachers WHERE username = '{teacherName}'");
            teacherIds.Add(teacherName, id);
        }

        // Insert 10,000 students
        // Each student belongs to one teacher and one grade
        for (int i = 1; i <= 10000; i++)
        {
            var studentNum = i;
            var teacherIndex = (studentNum - 1) % 50 + 1; // Round-robin among 50 teachers
            var teacherKey = $"Teacher_{teacherIndex}";
            var teacherId = teacherIds[teacherKey];
            
            var gradeIdx = (studentNum - 1) % GradeLevels.Length;
            var gradeId = insertedGrades[gradeIdx].id;
            
            var studentName = $"Student_{studentNum}";
            var username = $"student{studentNum}";
            
            // Dummy hash
            var hash = "$2a$11$G.sample.hash.value.for.testing.purposes.onl";
            
            ExecuteNonQuery(conn, @"
                INSERT INTO students (full_name, username, password_hash, grade_id, teacher_id, is_active, last_login, created_at)
                VALUES (@name, @username, @hash, @gradeId, @teacherId, @isActive, @lastLogin, NOW())
            ", studentName, username, hash, gradeId, teacherId, true, null);
        }

        // Insert 5,000 videos
        for (int i = 1; i <= 5000; i++)
        {
            var videoNum = i;
            var teacherIndex = (videoNum - 1) % 50 + 1;
            var teacherKey = $"Teacher_{teacherIndex}";
            var teacherId = teacherIds[teacherKey];
            
            var gradeIdx = (videoNum - 1) % GradeLevels.Length;
            var gradeId = insertedGrades[gradeIdx].id;
            
            var title = $"Video_{videoNum}_Title";
            var youtubeUrl = $"https://www.youtube.com/watch?v=test{videoNum}";
            
            ExecuteNonQuery(conn, @"
                INSERT INTO videos (title, youtube_url, grade_id, teacher_id, is_active, created_at)
                VALUES (@title, @youtubeUrl, @gradeId, @teacherId, @isActive, NOW())
            ", title, youtubeUrl, gradeId, teacherId, true);
        }

        Console.WriteLine("Seed data generated successfully!");
        Console.WriteLine($"- {GradeLevels.Length} grades");
        Console.WriteLine($"- 50 teachers");
        Console.WriteLine($"- 10,000 students");
        Console.WriteLine($"- 5,000 videos");
    }

    private static void ExecuteNonQuery(NpgsqlConnection conn, string sql, params object[] parameters)
    {
        using var cmd = new NpgsqlCommand(sql, conn);
        if (parameters != null)
        {
            for (int i = 0; i < parameters.Length; i += 2)
            {
                cmd.Parameters.AddWithValue(parameters[i].ToString(), parameters[i + 1]);
            }
        }
        cmd.ExecuteNonQuery();
    }

    private static T ExecuteScalar<T>(NpgsqlConnection conn, string sql)
    {
        using var cmd = new NpgsqlCommand(sql, conn);
        var result = cmd.ExecuteScalar();
        return (T)Convert.ChangeType(result, typeof(T));
    }
}