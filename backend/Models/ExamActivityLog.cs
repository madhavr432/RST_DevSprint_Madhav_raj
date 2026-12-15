using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Audit log of best-effort browser monitoring signals recorded during an active attempt.
/// </summary>
public class ExamActivityLog
{
    public int Id { get; set; }

    public int ExamAttemptId { get; set; }
    public ExamAttempt ExamAttempt { get; set; } = null!;

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public ActivityEventType EventType { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    [MaxLength(300)]
    public string? SnapshotPath { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
