using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Academic subject used to organize question banks and examinations.
/// </summary>
public class Subject
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public int CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<Examination> Examinations { get; set; } = new List<Examination>();
}
