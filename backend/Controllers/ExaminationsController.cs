using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Examiner")]
public class ExaminationsController(IExaminationService examinationService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExamSummaryDto>>> GetAllAsync(CancellationToken ct)
    {
        var exams = await examinationService.GetAllAsync(User.GetUserId(), User.GetUserRole(), ct);
        return Ok(exams);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ExamDetailDto>> GetByIdAsync(int id, CancellationToken ct)
    {
        var exam = await examinationService.GetByIdAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(exam);
    }

    [HttpGet("students")]
    public async Task<ActionResult<IReadOnlyList<EligibleStudentDto>>> GetEligibleStudentsAsync(CancellationToken ct)
    {
        var students = await examinationService.GetEligibleStudentsAsync(ct);
        return Ok(students);
    }

    [HttpPost]
    public async Task<ActionResult<ExamDetailDto>> CreateAsync(
        [FromBody] UpsertExaminationRequestDto request,
        CancellationToken ct)
    {
        var created = await examinationService.CreateAsync(request, User.GetUserId(), ct);
        return Created($"/api/examinations/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ExamDetailDto>> UpdateAsync(
        int id,
        [FromBody] UpsertExaminationRequestDto request,
        CancellationToken ct)
    {
        var updated = await examinationService.UpdateAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpPut("{id:int}/questions")]
    public async Task<ActionResult<ExamDetailDto>> UpdateQuestionsAsync(
        int id,
        [FromBody] UpdateExamQuestionsRequestDto request,
        CancellationToken ct)
    {
        var updated = await examinationService.UpdateQuestionsAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpPut("{id:int}/assignments")]
    public async Task<ActionResult<ExamDetailDto>> UpdateAssignmentsAsync(
        int id,
        [FromBody] UpdateExamAssignmentsRequestDto request,
        CancellationToken ct)
    {
        var updated = await examinationService.UpdateAssignmentsAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/publish")]
    public async Task<ActionResult<ExamDetailDto>> SetPublishStatusAsync(
        int id,
        [FromBody] PublishExaminationRequestDto request,
        CancellationToken ct)
    {
        var updated = await examinationService.SetPublishStatusAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken ct)
    {
        await examinationService.DeleteAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return NoContent();
    }
}
