using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IMonitoringService
{
    Task<ActivityLogDto> LogActivityAsync(int attemptId, int studentId, LogActivityRequestDto request, CancellationToken ct);
    Task<ExamMonitoringReportDto> GetExamReportAsync(int examinationId, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<IReadOnlyList<ActivityLogDto>> GetAttemptLogsAsync(int attemptId, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class MonitoringService(AppDbContext db) : IMonitoringService
{
    public async Task<ActivityLogDto> LogActivityAsync(
        int attemptId,
        int studentId,
        LogActivityRequestDto request,
        CancellationToken ct)
    {
        var attempt = await db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
            .Include(a => a.Student)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException($"Attempt with ID {attemptId} was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You cannot log activity for another student's attempt.");
        }

        if (attempt.Status != AttemptStatus.InProgress || DateTimeOffset.UtcNow >= attempt.EffectiveEndUtc)
        {
            throw new ConflictException("Activity cannot be logged after an attempt has ended.");
        }

        var log = new ExamActivityLog
        {
            ExamAttemptId = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            StudentId = studentId,
            EventType = request.EventType,
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(),
            OccurredAtUtc = DateTimeOffset.UtcNow
        };

        db.ExamActivityLogs.Add(log);
        await db.SaveChangesAsync(ct);

        return new ActivityLogDto
        {
            Id = log.Id,
            ExamAttemptId = log.ExamAttemptId,
            ExaminationId = log.ExaminationId,
            ExaminationTitle = attempt.Examination.Title,
            StudentId = log.StudentId,
            StudentName = attempt.Student.FullName,
            StudentEmail = attempt.Student.Email,
            EventType = log.EventType,
            Details = log.Details,
            OccurredAtUtc = log.OccurredAtUtc
        };
    }

    public async Task<ExamMonitoringReportDto> GetExamReportAsync(
        int examinationId,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examinationId, ct)
            ?? throw new NotFoundException($"Examination with ID {examinationId} was not found.");

        if (currentUserRole == UserRole.Examiner && exam.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only view monitoring logs for examinations that you created.");
        }

        var attempts = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExaminationId == examinationId)
            .Include(a => a.Student)
            .OrderBy(a => a.Student.FullName)
            .ToListAsync(ct);

        var logs = await ProjectLogs(
                db.ExamActivityLogs
                    .AsNoTracking()
                    .Where(l => l.ExaminationId == examinationId)
                    .OrderByDescending(l => l.OccurredAtUtc))
            .ToListAsync(ct);

        var logsByAttempt = logs.GroupBy(l => l.ExamAttemptId).ToDictionary(g => g.Key, g => g.ToList());

        var summaries = attempts.Select(a =>
        {
            var attemptLogs = logsByAttempt.TryGetValue(a.Id, out var list) ? list : [];
            var counts = CountEvents(attemptLogs.Select(l => l.EventType));

            return new StudentActivitySummaryDto
            {
                StudentId = a.StudentId,
                StudentName = a.Student.FullName,
                StudentEmail = a.Student.Email,
                AttemptId = a.Id,
                AttemptStatus = a.Status,
                TabSwitchCount = counts.TabSwitch,
                FocusLossCount = counts.FocusLoss,
                FullscreenExitCount = counts.FullscreenExit,
                CopyAttemptCount = counts.CopyAttempt,
                PasteAttemptCount = counts.PasteAttempt,
                ContextMenuAttemptCount = counts.ContextMenuAttempt,
                PrintScreenAttemptCount = counts.PrintScreenAttempt,
                OtherCount = counts.Other,
                TotalEvents = counts.Total
            };
        }).ToList();

        return new ExamMonitoringReportDto
        {
            ExaminationId = exam.Id,
            ExaminationTitle = exam.Title,
            Summaries = summaries,
            Logs = logs
        };
    }

    public async Task<IReadOnlyList<ActivityLogDto>> GetAttemptLogsAsync(
        int attemptId,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var attempt = await db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException($"Attempt with ID {attemptId} was not found.");

        if (currentUserRole == UserRole.Examiner && attempt.Examination.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only view monitoring logs for examinations that you created.");
        }

        return await ProjectLogs(
                db.ExamActivityLogs
                    .AsNoTracking()
                    .Where(l => l.ExamAttemptId == attemptId)
                    .OrderByDescending(l => l.OccurredAtUtc))
            .ToListAsync(ct);
    }

    internal static ActivityEventCountsDto CountEvents(IEnumerable<ActivityEventType> eventTypes)
    {
        var counts = new ActivityEventCountsDto();
        foreach (var ev in eventTypes)
        {
            switch (ev)
            {
                case ActivityEventType.TabSwitch:
                    counts.TabSwitch++;
                    break;
                case ActivityEventType.FocusLoss:
                    counts.FocusLoss++;
                    break;
                case ActivityEventType.FullscreenExit:
                    counts.FullscreenExit++;
                    break;
                case ActivityEventType.CopyAttempt:
                    counts.CopyAttempt++;
                    break;
                case ActivityEventType.PasteAttempt:
                    counts.PasteAttempt++;
                    break;
                case ActivityEventType.ContextMenuAttempt:
                    counts.ContextMenuAttempt++;
                    break;
                case ActivityEventType.PrintScreenAttempt:
                    counts.PrintScreenAttempt++;
                    break;
                default:
                    counts.Other++;
                    break;
            }
            counts.Total++;
        }
        return counts;
    }

    private static IQueryable<ActivityLogDto> ProjectLogs(IQueryable<ExamActivityLog> query) =>
        query.Select(l => new ActivityLogDto
        {
            Id = l.Id,
            ExamAttemptId = l.ExamAttemptId,
            ExaminationId = l.ExaminationId,
            ExaminationTitle = l.Examination.Title,
            StudentId = l.StudentId,
            StudentName = l.Student.FullName,
            StudentEmail = l.Student.Email,
            EventType = l.EventType,
            Details = l.Details,
            OccurredAtUtc = l.OccurredAtUtc
        });
}
