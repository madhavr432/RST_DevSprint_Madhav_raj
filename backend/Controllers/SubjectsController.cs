using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SubjectsController(ISubjectService subjectService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetAllAsync(CancellationToken ct)
    {
        var subjects = await subjectService.GetAllAsync(ct);
        return Ok(subjects);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SubjectDto>> GetByIdAsync(int id, CancellationToken ct)
    {
        var subject = await subjectService.GetByIdAsync(id, ct);
        return Ok(subject);
    }

    [HttpPost]
    [Authorize(Roles = "Administrator,Examiner")]
    public async Task<ActionResult<SubjectDto>> CreateAsync(
        [FromBody] CreateSubjectRequestDto request,
        CancellationToken ct)
    {
        var created = await subjectService.CreateAsync(request, User.GetUserId(), ct);
        return Created($"/api/subjects/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Administrator,Examiner")]
    public async Task<ActionResult<SubjectDto>> UpdateAsync(
        int id,
        [FromBody] UpdateSubjectRequestDto request,
        CancellationToken ct)
    {
        var updated = await subjectService.UpdateAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Administrator,Examiner")]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken ct)
    {
        await subjectService.DeleteAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return NoContent();
    }
}
