using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ResultsController(IResultService resultService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExamResultDto>>> GetResultsAsync(
        [FromQuery] int? examinationId,
        CancellationToken ct)
    {
        var results = await resultService.GetResultsAsync(examinationId, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(results);
    }

    [HttpGet("attempt/{attemptId:int}")]
    public async Task<ActionResult<ExamResultDto>> GetByAttemptAsync(int attemptId, CancellationToken ct)
    {
        var result = await resultService.GetByAttemptIdAsync(attemptId, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(result);
    }

    [HttpGet("attempt/{attemptId:int}/review")]
    public async Task<ActionResult<ExamResultReviewDto>> GetAttemptReviewAsync(int attemptId, CancellationToken ct)
    {
        var review = await resultService.GetAttemptReviewAsync(attemptId, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(review);
    }
}
