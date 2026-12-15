using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Examiner")]
public class MonitoringController(IMonitoringService monitoringService) : ControllerBase
{
    [HttpGet("exam/{examinationId:int}")]
    public async Task<ActionResult<ExamMonitoringReportDto>> GetExamReportAsync(int examinationId, CancellationToken ct)
    {
        var report = await monitoringService.GetExamReportAsync(examinationId, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(report);
    }

    [HttpGet("attempt/{attemptId:int}")]
    public async Task<ActionResult<IReadOnlyList<ActivityLogDto>>> GetAttemptLogsAsync(int attemptId, CancellationToken ct)
    {
        var logs = await monitoringService.GetAttemptLogsAsync(attemptId, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(logs);
    }

    [HttpGet("snapshots/{logId:int}")]
    public async Task<IActionResult> GetSnapshotAsync(int logId, CancellationToken ct)
    {
        var bytes = await monitoringService.GetSnapshotAsync(logId, User.GetUserId(), User.GetUserRole(), ct);
        return File(bytes, "image/jpeg");
    }
}
