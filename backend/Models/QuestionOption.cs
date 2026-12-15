using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// One of the four answer choices for a multiple-choice question.
/// </summary>
public class QuestionOption
{
    public int Id { get; set; }

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    [Required, MaxLength(1000)]
    public string OptionText { get; set; } = string.Empty;

    [Range(1, 4)]
    public int OptionOrder { get; set; }

    /// <summary>
    /// Server-side answer key; never serialize in student-facing DTOs.
    /// </summary>
    public bool IsCorrect { get; set; }
}
