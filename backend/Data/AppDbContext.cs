using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.HasIndex(s => s.Code).IsUnique();
            entity.HasOne(s => s.CreatedByUser)
                .WithMany(u => u.CreatedSubjects)
                .HasForeignKey(s => s.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Question>(entity =>
        {
            entity.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(16);

            entity.HasOne(q => q.Subject)
                .WithMany(s => s.Questions)
                .HasForeignKey(q => q.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.CreatedByUser)
                .WithMany(u => u.CreatedQuestions)
                .HasForeignKey(q => q.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<QuestionOption>(entity =>
        {
            entity.HasIndex(o => new { o.QuestionId, o.OptionOrder }).IsUnique();
            entity.HasOne(o => o.Question)
                .WithMany(q => q.Options)
                .HasForeignKey(o => o.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Examination>(entity =>
        {
            entity.HasOne(e => e.Subject)
                .WithMany(s => s.Examinations)
                .HasForeignKey(e => e.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.CreatedByUser)
                .WithMany(u => u.CreatedExaminations)
                .HasForeignKey(e => e.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamQuestion>(entity =>
        {
            entity.HasIndex(eq => new { eq.ExaminationId, eq.QuestionId }).IsUnique();

            entity.HasOne(eq => eq.Examination)
                .WithMany(e => e.ExamQuestions)
                .HasForeignKey(eq => eq.ExaminationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(eq => eq.Question)
                .WithMany(q => q.ExamQuestions)
                .HasForeignKey(eq => eq.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(entity =>
        {
            entity.HasIndex(ea => new { ea.ExaminationId, ea.StudentId }).IsUnique();

            entity.HasOne(ea => ea.Examination)
                .WithMany(e => e.ExamAssignments)
                .HasForeignKey(ea => ea.ExaminationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ea => ea.Student)
                .WithMany(u => u.ExamAssignments)
                .HasForeignKey(ea => ea.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(entity =>
        {
            entity.HasIndex(a => new { a.ExaminationId, a.StudentId }).IsUnique();
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(24);

            entity.HasOne(a => a.Examination)
                .WithMany(e => e.ExamAttempts)
                .HasForeignKey(a => a.ExaminationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Student)
                .WithMany(u => u.ExamAttempts)
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.HasIndex(sa => new { sa.ExamAttemptId, sa.QuestionId }).IsUnique();

            entity.HasOne(sa => sa.ExamAttempt)
                .WithMany(a => a.Answers)
                .HasForeignKey(sa => sa.ExamAttemptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sa => sa.Question)
                .WithMany()
                .HasForeignKey(sa => sa.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sa => sa.SelectedOption)
                .WithMany()
                .HasForeignKey(sa => sa.SelectedOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamResult>(entity =>
        {
            entity.HasIndex(r => r.ExamAttemptId).IsUnique();
            entity.Property(r => r.Percentage).HasPrecision(5, 2);

            entity.HasOne(r => r.ExamAttempt)
                .WithOne(a => a.Result)
                .HasForeignKey<ExamResult>(r => r.ExamAttemptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Examination)
                .WithMany()
                .HasForeignKey(r => r.ExaminationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Student)
                .WithMany()
                .HasForeignKey(r => r.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamActivityLog>(entity =>
        {
            entity.Property(l => l.EventType).HasConversion<string>().HasMaxLength(40);
            entity.HasIndex(l => new { l.ExaminationId, l.StudentId, l.OccurredAtUtc });
            entity.HasIndex(l => new { l.ExamAttemptId, l.OccurredAtUtc });

            entity.HasOne(l => l.ExamAttempt)
                .WithMany(a => a.ActivityLogs)
                .HasForeignKey(l => l.ExamAttemptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.Examination)
                .WithMany(e => e.ActivityLogs)
                .HasForeignKey(l => l.ExaminationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Student)
                .WithMany()
                .HasForeignKey(l => l.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
