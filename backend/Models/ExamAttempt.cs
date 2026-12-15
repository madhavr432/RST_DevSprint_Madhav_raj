namespace ExamSphere.Api.Models;

/// <summary>
/// Tracks an individual student's examination sitting with authoritative server-side deadlines.
/// </summary>
public class ExamAttempt
{
    public int Id { get; set; }

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset EffectiveEndUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }

    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;

    public ICollection<StudentAnswer> Answers { get; set; } = new List<StudentAnswer>();
    public ExamResult? Result { get; set; }
    public ICollection<ExamActivityLog> ActivityLogs { get; set; } = new List<ExamActivityLog>();
}
