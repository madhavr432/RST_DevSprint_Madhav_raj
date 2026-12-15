using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs;

public class LogActivityRequestDto
{
    [Required]
    public ActivityEventType EventType { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    [MaxLength(600_000)]
    public string? SnapshotBase64 { get; set; }
}

public class ActivityLogDto
{
    public int Id { get; set; }
    public int ExamAttemptId { get; set; }
    public int ExaminationId { get; set; }
    public string ExaminationTitle { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public ActivityEventType EventType { get; set; }
    public string? Details { get; set; }
    public bool HasSnapshot { get; set; }
    public string? SnapshotUrl { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

public class StudentActivitySummaryDto
{
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public int AttemptId { get; set; }
    public AttemptStatus AttemptStatus { get; set; }
    public int TabSwitchCount { get; set; }
    public int FocusLossCount { get; set; }
    public int FullscreenExitCount { get; set; }
    public int CopyAttemptCount { get; set; }
    public int PasteAttemptCount { get; set; }
    public int ContextMenuAttemptCount { get; set; }
    public int PrintScreenAttemptCount { get; set; }
    public int CameraViolationCount { get; set; }
    public int AudioViolationCount { get; set; }
    public int OtherCount { get; set; }
    public int TotalEvents { get; set; }
}

public class ExamMonitoringReportDto
{
    public int ExaminationId { get; set; }
    public string ExaminationTitle { get; set; } = string.Empty;
    public IReadOnlyList<StudentActivitySummaryDto> Summaries { get; set; } = Array.Empty<StudentActivitySummaryDto>();
    public IReadOnlyList<ActivityLogDto> Logs { get; set; } = Array.Empty<ActivityLogDto>();
}
