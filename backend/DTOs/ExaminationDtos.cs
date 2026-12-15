using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs;

public class EligibleStudentDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class ExamQuestionDetailDto
{
    public int QuestionId { get; set; }
    public int QuestionOrder { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; }
    public int Marks { get; set; }
    public string SubjectName { get; set; } = string.Empty;
}

public class ExamSummaryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public int CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTimeOffset ScheduledStartUtc { get; set; }
    public DateTimeOffset ScheduledEndUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public bool RequireAiProctoring { get; set; }
    public string ScheduleStatus { get; set; } = string.Empty;
    public int QuestionCount { get; set; }
    public int AssignedStudentCount { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class ExamDetailDto : ExamSummaryDto
{
    public string? Instructions { get; set; }
    public IReadOnlyList<ExamQuestionDetailDto> Questions { get; set; } = Array.Empty<ExamQuestionDetailDto>();
    public IReadOnlyList<EligibleStudentDto> AssignedStudents { get; set; } = Array.Empty<EligibleStudentDto>();
}

public class InlineExamQuestionDto
{
    [Required, MaxLength(2000)]
    public string QuestionText { get; set; } = string.Empty;

    [Required]
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;

    [Range(1, 100)]
    public int Marks { get; set; } = 1;

    [Required]
    public List<UpsertQuestionOptionDto> Options { get; set; } = [];
}

public class UpsertExaminationRequestDto
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string? Description { get; set; }

    [MaxLength(3000)]
    public string? Instructions { get; set; }

    [Range(1, int.MaxValue)]
    public int SubjectId { get; set; }

    [Range(0, 10000)]
    public int PassingMarks { get; set; }

    [Required]
    public DateTimeOffset ScheduledStartUtc { get; set; }

    [Required]
    public DateTimeOffset ScheduledEndUtc { get; set; }

    [Range(1, 600)]
    public int? DurationMinutes { get; set; }

    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public bool RequireAiProctoring { get; set; } = true;

    public List<int> QuestionIds { get; set; } = [];
    public List<InlineExamQuestionDto> NewQuestions { get; set; } = [];
    public List<int> StudentIds { get; set; } = [];
}

public class UpdateExamQuestionsRequestDto
{
    [Required]
    public List<int> QuestionIds { get; set; } = [];
}

public class UpdateExamAssignmentsRequestDto
{
    [Required]
    public List<int> StudentIds { get; set; } = [];
}

public class PublishExaminationRequestDto
{
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
}
