using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs;

public class QuestionOptionDto
{
    public int Id { get; set; }
    public string OptionText { get; set; } = string.Empty;
    public int OptionOrder { get; set; }
    public bool IsCorrect { get; set; }
}

public class UpsertQuestionOptionDto
{
    [Required, MaxLength(1000)]
    public string OptionText { get; set; } = string.Empty;

    [Range(1, 4)]
    public int OptionOrder { get; set; }

    public bool IsCorrect { get; set; }
}

public class QuestionDto
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; }
    public int Marks { get; set; }
    public int CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public IReadOnlyList<QuestionOptionDto> Options { get; set; } = Array.Empty<QuestionOptionDto>();
}

public class UpsertQuestionRequestDto
{
    [Range(1, int.MaxValue)]
    public int SubjectId { get; set; }

    [Required, MaxLength(2000)]
    public string QuestionText { get; set; } = string.Empty;

    [Required]
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;

    [Range(1, 100)]
    public int Marks { get; set; } = 1;

    [Required]
    public List<UpsertQuestionOptionDto> Options { get; set; } = [];
}
