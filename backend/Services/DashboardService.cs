using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class DashboardService(AppDbContext db) : IDashboardService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var examsQuery = db.Examinations.AsNoTracking().AsQueryable();
        if (currentUserRole == UserRole.Examiner)
        {
            examsQuery = examsQuery.Where(e => e.CreatedByUserId == currentUserId);
        }

        var exams = await examsQuery
            .OrderByDescending(e => e.CreatedAtUtc)
            .Select(e => new
            {
                e.Id,
                e.Title,
                SubjectName = e.Subject.Name,
                e.ScheduledStartUtc,
                e.ScheduledEndUtc,
                e.IsPublished,
                e.ResultsPublished,
                AssignedCount = e.ExamAssignments.Count,
                AttemptedCount = e.ExamAttempts.Count,
                FinalizedCount = e.ExamAttempts.Count(a => a.Status != AttemptStatus.InProgress)
            })
            .ToListAsync(ct);

        var examIds = exams.Select(e => e.Id).ToList();

        var results = await db.ExamResults
            .AsNoTracking()
            .Where(r => examIds.Contains(r.ExaminationId))
            .Select(r => new { r.ExaminationId, r.IsPassed, r.Percentage })
            .ToListAsync(ct);

        var activityLogs = await db.ExamActivityLogs
            .AsNoTracking()
            .Where(l => examIds.Contains(l.ExaminationId))
            .Select(l => new { l.ExamAttemptId, l.EventType, l.OccurredAtUtc })
            .ToListAsync(ct);

        var attempts = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => examIds.Contains(a.ExaminationId))
            .Select(a => new
            {
                a.Id,
                a.ExaminationId,
                ExaminationTitle = a.Examination.Title,
                a.StudentId,
                StudentName = a.Student.FullName,
                StudentEmail = a.Student.Email,
                a.Status
            })
            .ToListAsync(ct);

        int totalStudents;
        int totalExaminers;

        if (currentUserRole == UserRole.Administrator)
        {
            totalStudents = await db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Student, ct);
            totalExaminers = await db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Examiner, ct);
        }
        else
        {
            totalStudents = await db.ExamAssignments
                .AsNoTracking()
                .Where(ea => examIds.Contains(ea.ExaminationId))
                .Select(ea => ea.StudentId)
                .Distinct()
                .CountAsync(ct);
            totalExaminers = 1;
        }

        var now = DateTimeOffset.UtcNow;
        var resultsByExam = results.GroupBy(r => r.ExaminationId).ToDictionary(g => g.Key, g => g.ToList());

        var upcomingCount = 0;
        var activeCount = 0;
        var completedCount = 0;

        var participation = exams.Select(e =>
        {
            var scheduleStatus = ExaminationService.ComputeScheduleStatus(e.ScheduledStartUtc, e.ScheduledEndUtc, now);
            switch (scheduleStatus)
            {
                case "Upcoming": upcomingCount++; break;
                case "Active": activeCount++; break;
                default: completedCount++; break;
            }

            var examResults = resultsByExam.TryGetValue(e.Id, out var rList) ? rList : [];
            var passed = examResults.Count(r => r.IsPassed);
            var failed = examResults.Count - passed;
            var avgPct = examResults.Count > 0
                ? Math.Round(examResults.Average(r => r.Percentage), 2)
                : 0m;

            return new ExamParticipationSummaryDto
            {
                ExaminationId = e.Id,
                Title = e.Title,
                SubjectName = e.SubjectName,
                ScheduleStatus = scheduleStatus,
                IsPublished = e.IsPublished,
                ResultsPublished = e.ResultsPublished,
                AssignedCount = e.AssignedCount,
                AttemptedCount = e.AttemptedCount,
                FinalizedCount = e.FinalizedCount,
                PassedCount = passed,
                FailedCount = failed,
                AveragePercentage = avgPct
            };
        }).ToList();

        var logsByAttempt = activityLogs
            .GroupBy(l => l.ExamAttemptId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var studentActivities = attempts
            .Select(a =>
            {
                var logs = logsByAttempt.TryGetValue(a.Id, out var list) ? list : [];
                var counts = MonitoringService.CountEvents(logs.Select(l => l.EventType));
                DateTimeOffset? lastEventAt = logs.Count > 0 ? logs.Max(l => l.OccurredAtUtc) : null;

                return new DashboardStudentActivityDto
                {
                    AttemptId = a.Id,
                    ExaminationId = a.ExaminationId,
                    ExaminationTitle = a.ExaminationTitle,
                    StudentId = a.StudentId,
                    StudentName = a.StudentName,
                    StudentEmail = a.StudentEmail,
                    AttemptStatus = a.Status.ToString(),
                    TabSwitchCount = counts.TabSwitch,
                    FullscreenExitCount = counts.FullscreenExit,
                    CopyAttemptCount = counts.CopyAttempt,
                    FocusLossCount = counts.FocusLoss,
                    PasteAttemptCount = counts.PasteAttempt,
                    ContextMenuAttemptCount = counts.ContextMenuAttempt,
                    CameraViolationCount = counts.CameraViolation,
                    AudioViolationCount = counts.AudioViolation,
                    TotalEvents = counts.Total,
                    LastEventAtUtc = lastEventAt
                };
            })
            .OrderByDescending(sa => sa.TotalEvents)
            .ThenByDescending(sa => sa.LastEventAtUtc)
            .ToList();

        return new DashboardSummaryDto
        {
            TotalStudents = totalStudents,
            TotalExaminers = totalExaminers,
            TotalExaminations = exams.Count,
            UpcomingExaminations = upcomingCount,
            ActiveExaminations = activeCount,
            CompletedExaminations = completedCount,
            ExamParticipation = participation,
            ActivityCounts = MonitoringService.CountEvents(activityLogs.Select(l => l.EventType)),
            StudentActivities = studentActivities
        };
    }
}
