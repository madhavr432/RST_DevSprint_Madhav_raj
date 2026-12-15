using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetAllAsync(UserRole? role, bool? isActive, CancellationToken ct);
    Task<UserDto> GetByIdAsync(int id, CancellationToken ct);
    Task<UserDto> CreateAsync(CreateUserRequestDto request, CancellationToken ct);
    Task<UserDto> UpdateAsync(int id, UpdateUserRequestDto request, int currentAdminId, CancellationToken ct);
    Task<UserDto> SetActiveStatusAsync(int id, bool isActive, int currentAdminId, CancellationToken ct);
}

public static class UserMappingExtensions
{
    public static UserDto ToDto(this User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAtUtc = user.CreatedAtUtc
    };
}

public class UserService(AppDbContext db, IPasswordHasher<User> passwordHasher) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> GetAllAsync(UserRole? role, bool? isActive, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().AsQueryable();

        if (role.HasValue)
        {
            query = query.Where(u => u.Role == role.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        return await query
            .OrderByDescending(u => u.CreatedAtUtc)
            .ThenBy(u => u.Id)
            .Select(u => u.ToDto())
            .ToListAsync(ct);
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException($"User with ID {id} was not found.");
        return user.ToDto();
    }

    public async Task<UserDto> CreateAsync(CreateUserRequestDto request, CancellationToken ct)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);
        if (exists)
        {
            throw new ConflictException($"An account with email '{normalizedEmail}' already exists.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = request.Role,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return user.ToDto();
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequestDto request, int currentAdminId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException($"User with ID {id} was not found.");

        if (id == currentAdminId && (!request.IsActive || request.Role != UserRole.Administrator))
        {
            throw new BadRequestException("You cannot deactivate or change the role of your own administrator account.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var duplicateEmail = await db.Users.AnyAsync(u => u.Email == normalizedEmail && u.Id != id, ct);
        if (duplicateEmail)
        {
            throw new ConflictException($"Another account already uses email '{normalizedEmail}'.");
        }

        user.FullName = request.FullName.Trim();
        user.Email = normalizedEmail;
        user.Role = request.Role;
        user.IsActive = request.IsActive;

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        await db.SaveChangesAsync(ct);
        return user.ToDto();
    }

    public async Task<UserDto> SetActiveStatusAsync(int id, bool isActive, int currentAdminId, CancellationToken ct)
    {
        if (id == currentAdminId && !isActive)
        {
            throw new BadRequestException("You cannot deactivate your own administrator account.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException($"User with ID {id} was not found.");

        user.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        return user.ToDto();
    }
}
