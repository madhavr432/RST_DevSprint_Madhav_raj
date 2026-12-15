using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

/// <summary>
/// Populates initial demo users, subjects, MCQ questions, and a sample scheduled examination when the DB is empty.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<User> passwordHasher)
    {
        if (await db.Users.AnyAsync())
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        var admin = new User
        {
            FullName = "System Administrator",
            Email = "admin@examsphere.local",
            Role = UserRole.Administrator,
            IsActive = true,
            CreatedAtUtc = now
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, "Admin@123");

        var examiner = new User
        {
            FullName = "Dr. Priya Sharma",
            Email = "examiner@examsphere.local",
            Role = UserRole.Examiner,
            IsActive = true,
            CreatedAtUtc = now
        };
        examiner.PasswordHash = passwordHasher.HashPassword(examiner, "Examiner@123");

        var student1 = new User
        {
            FullName = "Aarav Verma",
            Email = "student1@examsphere.local",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAtUtc = now
        };
        student1.PasswordHash = passwordHasher.HashPassword(student1, "Student@123");

        var student2 = new User
        {
            FullName = "Neha Patel",
            Email = "student2@examsphere.local",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAtUtc = now
        };
        student2.PasswordHash = passwordHasher.HashPassword(student2, "Student@123");

        db.Users.AddRange(admin, examiner, student1, student2);
        await db.SaveChangesAsync();

        var dotnetSubject = new Subject
        {
            Name = ".NET Core & C# Fundamentals",
            Code = "DOTNET101",
            Description = "Core C#, ASP.NET Core Web API, Dependency Injection, and Entity Framework Core.",
            CreatedByUserId = examiner.Id,
            CreatedAtUtc = now
        };

        var dbSubject = new Subject
        {
            Name = "Relational Databases & SQL",
            Code = "DBMS101",
            Description = "PostgreSQL, normalization, indexing, ACID transactions, and query design.",
            CreatedByUserId = examiner.Id,
            CreatedAtUtc = now
        };

        db.Subjects.AddRange(dotnetSubject, dbSubject);
        await db.SaveChangesAsync();

        var questions = new List<Question>
        {
            CreateMcq(dotnetSubject.Id, examiner.Id, QuestionDifficulty.Easy, 2,
                "Which service lifetime creates a single instance per HTTP request in ASP.NET Core?",
                "Singleton", "Scoped", "Transient", "Static", 2, now),
            CreateMcq(dotnetSubject.Id, examiner.Id, QuestionDifficulty.Medium, 3,
                "Which EF Core method prevents tracking entities in read-only queries for better performance?",
                "AsNoTracking()", "IgnoreChanges()", "ReadOnly()", "DetachAll()", 1, now),
            CreateMcq(dotnetSubject.Id, examiner.Id, QuestionDifficulty.Medium, 3,
                "Which HTTP status code indicates an authenticated user lacks permission to access a resource?",
                "400 Bad Request", "401 Unauthorized", "403 Forbidden", "404 Not Found", 3, now),
            CreateMcq(dotnetSubject.Id, examiner.Id, QuestionDifficulty.Hard, 4,
                "In JWT authentication, which component verifies that the token payload has not been tampered with?",
                "Base64 Header", "Cryptographic Signature", "CORS Policy", "Cookie SameSite flag", 2, now),
            CreateMcq(dbSubject.Id, examiner.Id, QuestionDifficulty.Easy, 2,
                "Which SQL constraint guarantees that no duplicate values exist in a column?",
                "CHECK", "DEFAULT", "UNIQUE", "FOREIGN KEY", 3, now),
            CreateMcq(dbSubject.Id, examiner.Id, QuestionDifficulty.Medium, 3,
                "Which timestamp practice ensures consistent examination scheduling across timezones?",
                "Store local server time as string", "Store UTC timestamps on backend and convert on UI", "Use client browser Date.now()", "Store timezone offset only", 2, now)
        };

        db.Questions.AddRange(questions);
        await db.SaveChangesAsync();

        var sampleExam = new Examination
        {
            Title = ".NET Core Readiness Assessment",
            Description = "Evaluates foundational ASP.NET Core, JWT security, and EF Core concepts.",
            Instructions = "Do not switch tabs or exit fullscreen. Copy/paste is disabled and all activity events are recorded.",
            SubjectId = dotnetSubject.Id,
            CreatedByUserId = examiner.Id,
            TotalMarks = 12,
            PassingMarks = 6,
            ScheduledStartUtc = now.AddMinutes(-30),
            ScheduledEndUtc = now.AddDays(7),
            DurationMinutes = 20,
            IsPublished = true,
            ResultsPublished = true,
            CreatedAtUtc = now
        };

        db.Examinations.Add(sampleExam);
        await db.SaveChangesAsync();

        var dotnetQuestions = questions.Where(q => q.SubjectId == dotnetSubject.Id).ToList();
        for (int i = 0; i < dotnetQuestions.Count; i++)
        {
            db.ExamQuestions.Add(new ExamQuestion
            {
                ExaminationId = sampleExam.Id,
                QuestionId = dotnetQuestions[i].Id,
                QuestionOrder = i + 1,
                Marks = dotnetQuestions[i].Marks
            });
        }

        db.ExamAssignments.AddRange(
            new ExamAssignment { ExaminationId = sampleExam.Id, StudentId = student1.Id, AssignedAtUtc = now },
            new ExamAssignment { ExaminationId = sampleExam.Id, StudentId = student2.Id, AssignedAtUtc = now }
        );

        await db.SaveChangesAsync();
    }

    private static Question CreateMcq(
        int subjectId,
        int createdByUserId,
        QuestionDifficulty difficulty,
        int marks,
        string questionText,
        string opt1,
        string opt2,
        string opt3,
        string opt4,
        int correctOrder,
        DateTimeOffset now)
    {
        return new Question
        {
            SubjectId = subjectId,
            CreatedByUserId = createdByUserId,
            Difficulty = difficulty,
            Marks = marks,
            QuestionText = questionText,
            CreatedAtUtc = now,
            Options = new List<QuestionOption>
            {
                new() { OptionOrder = 1, OptionText = opt1, IsCorrect = correctOrder == 1 },
                new() { OptionOrder = 2, OptionText = opt2, IsCorrect = correctOrder == 2 },
                new() { OptionOrder = 3, OptionText = opt3, IsCorrect = correctOrder == 3 },
                new() { OptionOrder = 4, OptionText = opt4, IsCorrect = correctOrder == 4 }
            }
        };
    }
}
