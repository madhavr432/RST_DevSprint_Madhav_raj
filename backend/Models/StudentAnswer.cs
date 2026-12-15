namespace ExamSphere.Api.Models;

/// <summary>
/// Stores a student's selected option for a question within an active attempt.
/// </summary>
public class StudentAnswer
{
    public int Id { get; set; }

    public int ExamAttemptId { get; set; }
    public ExamAttempt ExamAttempt { get; set; } = null!;

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int SelectedOptionId { get; set; }
    public QuestionOption SelectedOption { get; set; } = null!;

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
