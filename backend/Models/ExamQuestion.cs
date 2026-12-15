namespace ExamSphere.Api.Models;

/// <summary>
/// Associates a question from the bank with a specific examination, preserving order and marks.
/// </summary>
public class ExamQuestion
{
    public int Id { get; set; }

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int QuestionOrder { get; set; }
    public int Marks { get; set; }
}
