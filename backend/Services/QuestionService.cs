using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IQuestionService
{
    Task<IReadOnlyList<QuestionDto>> GetAllAsync(int? subjectId, QuestionDifficulty? difficulty, CancellationToken ct);
    Task<QuestionDto> GetByIdAsync(int id, CancellationToken ct);
    Task<QuestionDto> CreateAsync(UpsertQuestionRequestDto request, int currentUserId, CancellationToken ct);
    Task<QuestionDto> UpdateAsync(int id, UpsertQuestionRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task DeleteAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class QuestionService(AppDbContext db) : IQuestionService
{
    public async Task<IReadOnlyList<QuestionDto>> GetAllAsync(
        int? subjectId,
        QuestionDifficulty? difficulty,
        CancellationToken ct)
    {
        var query = db.Questions
            .AsNoTracking()
            .AsQueryable();

        if (subjectId.HasValue)
        {
            query = query.Where(q => q.SubjectId == subjectId.Value);
        }

        if (difficulty.HasValue)
        {
            query = query.Where(q => q.Difficulty == difficulty.Value);
        }

        return await ProjectDto(
                query.OrderByDescending(q => q.CreatedAtUtc).ThenBy(q => q.Id))
            .ToListAsync(ct);
    }

    public async Task<QuestionDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var question = await ProjectDto(db.Questions.AsNoTracking().Where(q => q.Id == id))
            .FirstOrDefaultAsync(ct);

        return question ?? throw new NotFoundException($"Question with ID {id} was not found.");
    }

    private static IQueryable<QuestionDto> ProjectDto(IQueryable<Question> query) =>
        query.Select(q => new QuestionDto
        {
            Id = q.Id,
            SubjectId = q.SubjectId,
            SubjectName = q.Subject.Name,
            SubjectCode = q.Subject.Code,
            QuestionText = q.QuestionText,
            Difficulty = q.Difficulty,
            Marks = q.Marks,
            CreatedByUserId = q.CreatedByUserId,
            CreatedByName = q.CreatedByUser.FullName,
            CreatedAtUtc = q.CreatedAtUtc,
            Options = q.Options
                .OrderBy(o => o.OptionOrder)
                .Select(o => new QuestionOptionDto
                {
                    Id = o.Id,
                    OptionText = o.OptionText,
                    OptionOrder = o.OptionOrder,
                    IsCorrect = o.IsCorrect
                })
                .ToList()
        });

    public async Task<QuestionDto> CreateAsync(UpsertQuestionRequestDto request, int currentUserId, CancellationToken ct)
    {
        await ValidateRequestAsync(request, ct);

        var question = BuildQuestionEntity(
            request.SubjectId,
            request.QuestionText,
            request.Difficulty,
            request.Marks,
            request.Options,
            currentUserId,
            DateTimeOffset.UtcNow);

        db.Questions.Add(question);
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(question.Id, ct);
    }

    public async Task<QuestionDto> UpdateAsync(
        int id,
        UpsertQuestionRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new NotFoundException($"Question with ID {id} was not found.");

        if (currentUserRole != UserRole.Administrator && question.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only modify questions that you created.");
        }

        if (await db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id && eq.Examination.ExamAttempts.Any(), ct))
        {
            throw new ConflictException("Cannot modify a question that is already used in an examination with student attempts.");
        }

        await ValidateRequestAsync(request, ct);

        var oldMarks = question.Marks;
        question.SubjectId = request.SubjectId;
        question.QuestionText = request.QuestionText.Trim();
        question.Difficulty = request.Difficulty;
        question.Marks = request.Marks;

        // Update existing 4 options in place by OptionOrder to preserve option IDs and avoid unique index conflicts.
        var existingByOrder = question.Options.ToDictionary(o => o.OptionOrder);
        foreach (var optDto in request.Options.OrderBy(o => o.OptionOrder))
        {
            if (existingByOrder.TryGetValue(optDto.OptionOrder, out var existingOption))
            {
                existingOption.OptionText = optDto.OptionText.Trim();
                existingOption.IsCorrect = optDto.IsCorrect;
            }
            else
            {
                question.Options.Add(new QuestionOption
                {
                    OptionOrder = optDto.OptionOrder,
                    OptionText = optDto.OptionText.Trim(),
                    IsCorrect = optDto.IsCorrect
                });
            }
        }

        // Keep unattempted examination snapshots and TotalMarks consistent when question marks change.
        if (oldMarks != request.Marks)
        {
            var linkedExamQuestions = await db.ExamQuestions
                .Include(eq => eq.Examination)
                .Where(eq => eq.QuestionId == id)
                .ToListAsync(ct);

            foreach (var eq in linkedExamQuestions)
            {
                var updatedTotal = eq.Examination.TotalMarks - eq.Marks + request.Marks;
                if (eq.Examination.PassingMarks > updatedTotal)
                {
                    throw new ConflictException(
                        $"Cannot reduce marks for this question because examination '{eq.Examination.Title}' has passing marks ({eq.Examination.PassingMarks}) exceeding the new total ({updatedTotal}).");
                }
                eq.Marks = request.Marks;
                eq.Examination.TotalMarks = updatedTotal;
            }
        }

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(question.Id, ct);
    }

    public async Task DeleteAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct)
    {
        var question = await db.Questions.FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new NotFoundException($"Question with ID {id} was not found.");

        if (currentUserRole != UserRole.Administrator && question.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only delete questions that you created.");
        }

        if (await db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id, ct))
        {
            throw new ConflictException("Cannot delete a question that is already used in an examination.");
        }

        db.Questions.Remove(question);
        await db.SaveChangesAsync(ct);
    }

    private async Task ValidateRequestAsync(UpsertQuestionRequestDto request, CancellationToken ct)
    {
        if (!await db.Subjects.AnyAsync(s => s.Id == request.SubjectId, ct))
        {
            throw new NotFoundException($"Subject with ID {request.SubjectId} was not found.");
        }

        ValidateMcqOptionsAndFields(request.QuestionText, request.Marks, request.Options);
    }

    internal static void ValidateMcqOptionsAndFields(
        string questionText,
        int marks,
        IReadOnlyList<UpsertQuestionOptionDto> options)
    {
        if (string.IsNullOrWhiteSpace(questionText))
        {
            throw new BadRequestException("Question text is required.");
        }

        if (marks < 1 || marks > 100)
        {
            throw new BadRequestException("Question marks must be between 1 and 100.");
        }

        if (options.Count != 4)
        {
            throw new BadRequestException("Every MCQ must have exactly 4 options.");
        }

        var orders = options.Select(o => o.OptionOrder).OrderBy(x => x).ToArray();
        if (!orders.SequenceEqual([1, 2, 3, 4]))
        {
            throw new BadRequestException("Options must have distinct OptionOrder values 1, 2, 3, and 4.");
        }

        if (options.Any(o => string.IsNullOrWhiteSpace(o.OptionText)))
        {
            throw new BadRequestException("All 4 options must contain non-empty text.");
        }

        if (options.Count(o => o.IsCorrect) != 1)
        {
            throw new BadRequestException("Every MCQ must have exactly 1 correct option.");
        }
    }

    internal static Question BuildQuestionEntity(
        int subjectId,
        string questionText,
        QuestionDifficulty difficulty,
        int marks,
        IEnumerable<UpsertQuestionOptionDto> options,
        int createdByUserId,
        DateTimeOffset now)
    {
        return new Question
        {
            SubjectId = subjectId,
            QuestionText = questionText.Trim(),
            Difficulty = difficulty,
            Marks = marks,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = now,
            Options = options
                .OrderBy(o => o.OptionOrder)
                .Select(o => new QuestionOption
                {
                    OptionText = o.OptionText.Trim(),
                    OptionOrder = o.OptionOrder,
                    IsCorrect = o.IsCorrect
                })
                .ToList()
        };
    }
}
