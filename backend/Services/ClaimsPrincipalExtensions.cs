using System.Security.Claims;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

/// <summary>
/// Shared helpers for extracting authenticated identity claims in controllers.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(raw, out var userId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }
        return userId;
    }

    public static UserRole GetUserRole(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.Role);
        if (!Enum.TryParse<UserRole>(raw, out var role))
        {
            throw new UnauthorizedException("Invalid role claim in token.");
        }
        return role;
    }
}
