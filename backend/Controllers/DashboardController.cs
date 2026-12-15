using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Examiner")]
public class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummaryAsync(CancellationToken ct)
    {
        var summary = await dashboardService.GetSummaryAsync(User.GetUserId(), User.GetUserRole(), ct);
        return Ok(summary);
    }
}
