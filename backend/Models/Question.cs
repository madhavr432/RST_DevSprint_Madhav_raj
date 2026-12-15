using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Multiple-choice question belonging to a subject's question bank.
/// </summary>
public class Question
{
    public int Id { get; set; }

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    [Required, MaxLength(2000)]
    public string QuestionText { get; set; } = string.Empty;

    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;

    [Range(1, 100)]
    public int Marks { get; set; } = 1;

    public int CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
}
