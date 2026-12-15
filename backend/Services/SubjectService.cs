using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface ISubjectService
{
    Task<IReadOnlyList<SubjectDto>> GetAllAsync(CancellationToken ct);
    Task<SubjectDto> GetByIdAsync(int id, CancellationToken ct);
    Task<SubjectDto> CreateAsync(CreateSubjectRequestDto request, int currentUserId, CancellationToken ct);
    Task<SubjectDto> UpdateAsync(int id, UpdateSubjectRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task DeleteAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class SubjectService(AppDbContext db) : ISubjectService
{
    public async Task<IReadOnlyList<SubjectDto>> GetAllAsync(CancellationToken ct)
    {
        return await ProjectDto(db.Subjects.AsNoTracking().OrderBy(s => s.Name))
            .ToListAsync(ct);
    }

    public async Task<SubjectDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var subject = await ProjectDto(db.Subjects.AsNoTracking().Where(s => s.Id == id))
            .FirstOrDefaultAsync(ct);

        return subject ?? throw new NotFoundException($"Subject with ID {id} was not found.");
    }

    private static IQueryable<SubjectDto> ProjectDto(IQueryable<Subject> query) =>
        query.Select(s => new SubjectDto
        {
            Id = s.Id,
            Name = s.Name,
            Code = s.Code,
            Description = s.Description,
            CreatedByUserId = s.CreatedByUserId,
            CreatedByName = s.CreatedByUser.FullName,
            QuestionCount = s.Questions.Count,
            CreatedAtUtc = s.CreatedAtUtc
        });

    public async Task<SubjectDto> CreateAsync(CreateSubjectRequestDto request, int currentUserId, CancellationToken ct)
    {
        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await db.Subjects.AnyAsync(s => s.Code == normalizedCode, ct))
        {
            throw new ConflictException($"A subject with code '{normalizedCode}' already exists.");
        }

        var subject = new Subject
        {
            Name = request.Name.Trim(),
            Code = normalizedCode,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            CreatedByUserId = currentUserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        db.Subjects.Add(subject);
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(subject.Id, ct);
    }

    public async Task<SubjectDto> UpdateAsync(
        int id,
        UpdateSubjectRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException($"Subject with ID {id} was not found.");

        if (currentUserRole != UserRole.Administrator && subject.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only modify subjects that you created.");
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await db.Subjects.AnyAsync(s => s.Code == normalizedCode && s.Id != id, ct))
        {
            throw new ConflictException($"Another subject already uses code '{normalizedCode}'.");
        }

        subject.Name = request.Name.Trim();
        subject.Code = normalizedCode;
        subject.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(subject.Id, ct);
    }

    public async Task DeleteAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct)
    {
        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException($"Subject with ID {id} was not found.");

        if (currentUserRole != UserRole.Administrator && subject.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only delete subjects that you created.");
        }

        var hasQuestions = await db.Questions.AnyAsync(q => q.SubjectId == id, ct);
        var hasExaminations = await db.Examinations.AnyAsync(e => e.SubjectId == id, ct);
        if (hasQuestions || hasExaminations)
        {
            throw new ConflictException("Cannot delete a subject that has existing questions or examinations.");
        }

        db.Subjects.Remove(subject);
        await db.SaveChangesAsync(ct);
    }
}
