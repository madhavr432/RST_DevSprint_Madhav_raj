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
