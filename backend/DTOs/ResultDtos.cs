using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs;

public class ExamResultDto
{
    public int Id { get; set; }
    public int ExamAttemptId { get; set; }
    public int ExaminationId { get; set; }
    public string ExaminationTitle { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool IsPassed { get; set; }
    public AttemptStatus AttemptStatus { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset EvaluatedAtUtc { get; set; }
    public bool ResultsPublished { get; set; }
}

public class ReviewOptionDto
{
    public int Id { get; set; }
    public int OptionOrder { get; set; }
    public string OptionText { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public bool IsSelected { get; set; }
}

public class QuestionReviewItemDto
{
    public int QuestionId { get; set; }
    public int QuestionOrder { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; }
    public int MaxMarks { get; set; }
    public int EarnedMarks { get; set; }
    public string Status { get; set; } = string.Empty;
    public IReadOnlyList<ReviewOptionDto> Options { get; set; } = Array.Empty<ReviewOptionDto>();
}

public class ExamResultReviewDto
{
    public ExamResultDto Summary { get; set; } = null!;
    public IReadOnlyList<QuestionReviewItemDto> Questions { get; set; } = Array.Empty<QuestionReviewItemDto>();
}
