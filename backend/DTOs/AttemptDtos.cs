using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs;

public class AssignedExamDto
{
    public int ExaminationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Instructions { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTimeOffset ScheduledStartUtc { get; set; }
    public DateTimeOffset ScheduledEndUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public int QuestionCount { get; set; }
    public bool ResultsPublished { get; set; }
    public bool RequireAiProctoring { get; set; }
    public string StudentExamStatus { get; set; } = string.Empty;
    public int? AttemptId { get; set; }
    public DateTimeOffset? EffectiveEndUtc { get; set; }
    public int? RemainingSeconds { get; set; }
    public DateTimeOffset ServerUtcNow { get; set; }
}

/// <summary>
/// Student-facing MCQ option. Intentionally omits IsCorrect.
/// </summary>
public class AttemptOptionDto
{
    public int Id { get; set; }
    public string OptionText { get; set; } = string.Empty;
    public int OptionOrder { get; set; }
}

public class AttemptQuestionDto
{
    public int QuestionId { get; set; }
    public int QuestionOrder { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; }
    public int Marks { get; set; }
    public int? SelectedOptionId { get; set; }
    public IReadOnlyList<AttemptOptionDto> Options { get; set; } = Array.Empty<AttemptOptionDto>();
}

public class AttemptSessionDto
{
    public int AttemptId { get; set; }
    public int ExaminationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset EffectiveEndUtc { get; set; }
    public DateTimeOffset ServerUtcNow { get; set; }
    public int RemainingSeconds { get; set; }
    public AttemptStatus Status { get; set; }
    public bool RequireAiProctoring { get; set; }
    public IReadOnlyList<AttemptQuestionDto> Questions { get; set; } = Array.Empty<AttemptQuestionDto>();
}

public class SaveAnswerRequestDto
{
    [Range(1, int.MaxValue)]
    public int QuestionId { get; set; }

    [Range(1, int.MaxValue)]
    public int SelectedOptionId { get; set; }
}

public class SaveAnswerResponseDto
{
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public int SelectedOptionId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset ServerUtcNow { get; set; }
    public int RemainingSeconds { get; set; }
}

public class SubmitAttemptResponseDto
{
    public int AttemptId { get; set; }
    public int ExaminationId { get; set; }
    public AttemptStatus Status { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public bool ResultsPublished { get; set; }
    public ExamResultDto? Result { get; set; }
}
