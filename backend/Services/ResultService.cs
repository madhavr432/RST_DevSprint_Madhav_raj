using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IResultService
{
    Task<IReadOnlyList<ExamResultDto>> GetResultsAsync(int? examinationId, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<ExamResultDto> GetByAttemptIdAsync(int attemptId, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class ResultService(AppDbContext db) : IResultService
{
    public async Task<IReadOnlyList<ExamResultDto>> GetResultsAsync(
        int? examinationId,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var query = db.ExamResults.AsNoTracking().AsQueryable();

        if (examinationId.HasValue)
        {
            query = query.Where(r => r.ExaminationId == examinationId.Value);
        }

        query = currentUserRole switch
        {
            UserRole.Student => query.Where(r => r.StudentId == currentUserId && r.Examination.ResultsPublished),
            UserRole.Examiner => query.Where(r => r.Examination.CreatedByUserId == currentUserId),
            UserRole.Administrator => query,
            _ => throw new ForbiddenException("Invalid user role.")
        };

        return await ProjectDto(query.OrderByDescending(r => r.EvaluatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<ExamResultDto> GetByAttemptIdAsync(
        int attemptId,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var result = await ProjectDto(db.ExamResults.AsNoTracking().Where(r => r.ExamAttemptId == attemptId))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Result for attempt {attemptId} was not found.");

        if (currentUserRole == UserRole.Student)
        {
            if (result.StudentId != currentUserId)
            {
                throw new ForbiddenException("You can only view your own examination results.");
            }
            if (!result.ResultsPublished)
            {
                throw new ForbiddenException("Results for this examination have not been published yet.");
            }
        }
        else if (currentUserRole == UserRole.Examiner)
        {
            var ownsExam = await db.Examinations
                .AsNoTracking()
                .AnyAsync(e => e.Id == result.ExaminationId && e.CreatedByUserId == currentUserId, ct);
            if (!ownsExam)
            {
                throw new ForbiddenException("You can only view results for examinations that you created.");
            }
        }

        return result;
    }

    internal static IQueryable<ExamResultDto> ProjectDto(IQueryable<ExamResult> query) =>
        query.Select(r => new ExamResultDto
        {
            Id = r.Id,
            ExamAttemptId = r.ExamAttemptId,
            ExaminationId = r.ExaminationId,
            ExaminationTitle = r.Examination.Title,
            SubjectName = r.Examination.Subject.Name,
            StudentId = r.StudentId,
            StudentName = r.Student.FullName,
            StudentEmail = r.Student.Email,
            ObtainedMarks = r.ObtainedMarks,
            TotalMarks = r.TotalMarks,
            PassingMarks = r.Examination.PassingMarks,
            Percentage = r.Percentage,
            IsPassed = r.IsPassed,
            AttemptStatus = r.ExamAttempt.Status,
            StartedAtUtc = r.ExamAttempt.StartedAtUtc,
            SubmittedAtUtc = r.ExamAttempt.SubmittedAtUtc,
            EvaluatedAtUtc = r.EvaluatedAtUtc,
            ResultsPublished = r.Examination.ResultsPublished
        });
}
