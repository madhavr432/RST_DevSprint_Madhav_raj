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
    Task<byte[]> GetSnapshotAsync(int logId, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class MonitoringService(AppDbContext db, IWebHostEnvironment env) : IMonitoringService
{
    private const int MaxSnapshotBytes = 400_000;

    private string SnapshotRoot => Path.GetFullPath(Path.Combine(env.ContentRootPath, "Uploads", "proctoring"));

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

        string? snapshotRelativePath = null;
        string? snapshotFullPath = null;
        if (!string.IsNullOrWhiteSpace(request.SnapshotBase64))
        {
            (snapshotRelativePath, snapshotFullPath) = await SaveSnapshotAsync(
                attempt.ExaminationId, attempt.Id, request.SnapshotBase64, ct);
        }

        var log = new ExamActivityLog
        {
            ExamAttemptId = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            StudentId = studentId,
            EventType = request.EventType,
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(),
            SnapshotPath = snapshotRelativePath,
            OccurredAtUtc = DateTimeOffset.UtcNow
        };

        db.ExamActivityLogs.Add(log);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            if (!string.IsNullOrEmpty(snapshotFullPath) && File.Exists(snapshotFullPath))
            {
                try { File.Delete(snapshotFullPath); } catch { /* Best-effort cleanup */ }
            }
            throw;
        }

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
            HasSnapshot = !string.IsNullOrEmpty(log.SnapshotPath),
            SnapshotUrl = !string.IsNullOrEmpty(log.SnapshotPath) ? $"/api/monitoring/snapshots/{log.Id}" : null,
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
                CameraViolationCount = counts.CameraViolation,
                AudioViolationCount = counts.AudioViolation,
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

    public async Task<byte[]> GetSnapshotAsync(
        int logId,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var log = await db.ExamActivityLogs
            .AsNoTracking()
            .Include(l => l.Examination)
            .FirstOrDefaultAsync(l => l.Id == logId, ct)
            ?? throw new NotFoundException($"Activity log with ID {logId} was not found.");

        if (currentUserRole == UserRole.Examiner && log.Examination.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only view snapshots for examinations that you created.");
        }

        if (string.IsNullOrWhiteSpace(log.SnapshotPath))
        {
            throw new NotFoundException("No snapshot is stored for this activity event.");
        }

        var rootWithSeparator = SnapshotRoot.EndsWith(Path.DirectorySeparatorChar)
            ? SnapshotRoot
            : SnapshotRoot + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(SnapshotRoot, log.SnapshotPath));
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            throw new NotFoundException("Snapshot file was not found on disk.");
        }

        return await File.ReadAllBytesAsync(fullPath, ct);
    }

    private async Task<(string RelativePath, string FullPath)> SaveSnapshotAsync(
        int examinationId,
        int attemptId,
        string rawBase64,
        CancellationToken ct)
    {
        var base64 = rawBase64.Trim();
        var commaIndex = base64.IndexOf(',');
        if (base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && commaIndex >= 0)
        {
            base64 = base64[(commaIndex + 1)..];
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            throw new BadRequestException("Invalid base64 image snapshot payload.");
        }

        if (bytes.Length == 0 || bytes.Length > MaxSnapshotBytes ||
            bytes.Length < 3 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF)
        {
            throw new BadRequestException("Snapshot must be a valid JPEG image under 400 KB.");
        }

        var relativePath = Path.Combine(
            examinationId.ToString(),
            attemptId.ToString(),
            $"{Guid.NewGuid():N}.jpg");
        var fullPath = Path.GetFullPath(Path.Combine(SnapshotRoot, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await File.WriteAllBytesAsync(fullPath, bytes, ct);
        return (relativePath.Replace('\\', '/'), fullPath);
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
                case ActivityEventType.NoFaceDetected:
                case ActivityEventType.MultipleFaces:
                case ActivityEventType.LookingAway:
                case ActivityEventType.PhoneDetected:
                case ActivityEventType.CameraOrMicBlocked:
                    counts.CameraViolation++;
                    break;
                case ActivityEventType.VoiceDetected:
                    counts.AudioViolation++;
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
            HasSnapshot = l.SnapshotPath != null,
            SnapshotUrl = l.SnapshotPath != null ? "/api/monitoring/snapshots/" + l.Id : null,
            OccurredAtUtc = l.OccurredAtUtc
        });
}
