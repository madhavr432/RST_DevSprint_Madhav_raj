namespace ExamSphere.Api.Models;

/// <summary>
/// Grants an eligible student access to attempt an examination.
/// </summary>
public class ExamAssignment
{
    public int Id { get; set; }

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
