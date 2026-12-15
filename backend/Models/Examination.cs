using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Scheduled examination with UTC start/end boundaries, optional per-attempt duration, and assigned students.
/// </summary>
public class Examination
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string? Description { get; set; }

    [MaxLength(3000)]
    public string? Instructions { get; set; }

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    public int CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }

    public DateTimeOffset ScheduledStartUtc { get; set; }
    public DateTimeOffset ScheduledEndUtc { get; set; }

    /// <summary>
    /// Optional per-student time limit in minutes. Effective deadline is Min(AttemptStart + Duration, ScheduledEndUtc).
    /// </summary>
    public int? DurationMinutes { get; set; }

    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public bool RequireAiProctoring { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
    public ICollection<ExamAssignment> ExamAssignments { get; set; } = new List<ExamAssignment>();
    public ICollection<ExamAttempt> ExamAttempts { get; set; } = new List<ExamAttempt>();
    public ICollection<ExamActivityLog> ActivityLogs { get; set; } = new List<ExamActivityLog>();
}
