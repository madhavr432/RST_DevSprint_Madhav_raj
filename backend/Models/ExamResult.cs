namespace ExamSphere.Api.Models;

/// <summary>
/// Automatically evaluated outcome of a finalized examination attempt.
/// </summary>
public class ExamResult
{
    public int Id { get; set; }

    public int ExamAttemptId { get; set; }
    public ExamAttempt ExamAttempt { get; set; } = null!;

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool IsPassed { get; set; }

    public DateTimeOffset EvaluatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
