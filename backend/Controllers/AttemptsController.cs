using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Student")]
public class AttemptsController(
    IAttemptService attemptService,
    IMonitoringService monitoringService) : ControllerBase
{
    [HttpGet("assigned")]
    public async Task<ActionResult<IReadOnlyList<AssignedExamDto>>> GetAssignedExamsAsync(CancellationToken ct)
    {
        var exams = await attemptService.GetAssignedExamsAsync(User.GetUserId(), ct);
        return Ok(exams);
    }

    [HttpPost("start/{examinationId:int}")]
    public async Task<ActionResult<AttemptSessionDto>> StartOrResumeAsync(int examinationId, CancellationToken ct)
    {
        var session = await attemptService.StartOrResumeAttemptAsync(examinationId, User.GetUserId(), ct);
        return Ok(session);
    }

    [HttpGet("{attemptId:int}")]
    public async Task<ActionResult<AttemptSessionDto>> GetSessionAsync(int attemptId, CancellationToken ct)
    {
        var session = await attemptService.GetAttemptSessionAsync(attemptId, User.GetUserId(), ct);
        return Ok(session);
    }

    [HttpPut("{attemptId:int}/answers")]
    public async Task<ActionResult<SaveAnswerResponseDto>> SaveAnswerAsync(
        int attemptId,
        [FromBody] SaveAnswerRequestDto request,
        CancellationToken ct)
    {
        var response = await attemptService.SaveAnswerAsync(attemptId, User.GetUserId(), request, ct);
        return Ok(response);
    }

    [HttpPost("{attemptId:int}/submit")]
    public async Task<ActionResult<SubmitAttemptResponseDto>> SubmitAsync(int attemptId, CancellationToken ct)
    {
        var response = await attemptService.SubmitAttemptAsync(attemptId, User.GetUserId(), ct);
        return Ok(response);
    }

    [HttpPost("{attemptId:int}/activity")]
    public async Task<ActionResult<ActivityLogDto>> LogActivityAsync(
        int attemptId,
        [FromBody] LogActivityRequestDto request,
        CancellationToken ct)
    {
        var log = await monitoringService.LogActivityAsync(attemptId, User.GetUserId(), request, ct);
        return Created($"/api/monitoring/attempt/{attemptId}", log);
    }
}
