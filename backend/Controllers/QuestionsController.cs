using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Examiner")]
public class QuestionsController(IQuestionService questionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<QuestionDto>>> GetAllAsync(
        [FromQuery] int? subjectId,
        [FromQuery] QuestionDifficulty? difficulty,
        CancellationToken ct)
    {
        var questions = await questionService.GetAllAsync(subjectId, difficulty, ct);
        return Ok(questions);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<QuestionDto>> GetByIdAsync(int id, CancellationToken ct)
    {
        var question = await questionService.GetByIdAsync(id, ct);
        return Ok(question);
    }

    [HttpPost]
    public async Task<ActionResult<QuestionDto>> CreateAsync(
        [FromBody] UpsertQuestionRequestDto request,
        CancellationToken ct)
    {
        var created = await questionService.CreateAsync(request, User.GetUserId(), ct);
        return Created($"/api/questions/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<QuestionDto>> UpdateAsync(
        int id,
        [FromBody] UpsertQuestionRequestDto request,
        CancellationToken ct)
    {
        var updated = await questionService.UpdateAsync(id, request, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken ct)
    {
        await questionService.DeleteAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return NoContent();
    }
}
