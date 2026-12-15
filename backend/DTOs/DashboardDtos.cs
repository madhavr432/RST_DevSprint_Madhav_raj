namespace ExamSphere.Api.DTOs;

public class ExamParticipationSummaryDto
{
    public int ExaminationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string ScheduleStatus { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public int AssignedCount { get; set; }
    public int AttemptedCount { get; set; }
    public int FinalizedCount { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public decimal AveragePercentage { get; set; }
}

public class ActivityEventCountsDto
{
    public int TabSwitch { get; set; }
    public int FocusLoss { get; set; }
    public int FullscreenExit { get; set; }
    public int CopyAttempt { get; set; }
    public int PasteAttempt { get; set; }
    public int ContextMenuAttempt { get; set; }
    public int PrintScreenAttempt { get; set; }
    public int Other { get; set; }
    public int Total { get; set; }
}

public class DashboardSummaryDto
{
    public int TotalStudents { get; set; }
    public int TotalExaminers { get; set; }
    public int TotalExaminations { get; set; }
    public int UpcomingExaminations { get; set; }
    public int ActiveExaminations { get; set; }
    public int CompletedExaminations { get; set; }
    public IReadOnlyList<ExamParticipationSummaryDto> ExamParticipation { get; set; } = Array.Empty<ExamParticipationSummaryDto>();
    public ActivityEventCountsDto ActivityCounts { get; set; } = new();
}
