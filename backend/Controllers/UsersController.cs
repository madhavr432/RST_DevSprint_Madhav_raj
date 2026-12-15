using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator")]
public class UsersController(IUserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAllAsync(
        [FromQuery] UserRole? role,
        [FromQuery] bool? isActive,
        CancellationToken ct)
    {
        var users = await userService.GetAllAsync(role, isActive, ct);
        return Ok(users);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDto>> GetByIdAsync(int id, CancellationToken ct)
    {
        var user = await userService.GetByIdAsync(id, ct);
        return Ok(user);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateAsync(
        [FromBody] CreateUserRequestDto request,
        CancellationToken ct)
    {
        var created = await userService.CreateAsync(request, ct);
        return Created($"/api/users/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> UpdateAsync(
        int id,
        [FromBody] UpdateUserRequestDto request,
        CancellationToken ct)
    {
        var currentAdminId = User.GetUserId();
        var updated = await userService.UpdateAsync(id, request, currentAdminId, ct);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<UserDto>> UpdateStatusAsync(
        int id,
        [FromBody] UpdateUserStatusDto request,
        CancellationToken ct)
    {
        var currentAdminId = User.GetUserId();
        var updated = await userService.SetActiveStatusAsync(id, request.IsActive, currentAdminId, ct);
        return Ok(updated);
    }
}
