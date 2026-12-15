using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IExaminationService
{
    Task<IReadOnlyList<ExamSummaryDto>> GetAllAsync(int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<ExamDetailDto> GetByIdAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<IReadOnlyList<EligibleStudentDto>> GetEligibleStudentsAsync(CancellationToken ct);
    Task<ExamDetailDto> CreateAsync(UpsertExaminationRequestDto request, int currentUserId, CancellationToken ct);
    Task<ExamDetailDto> UpdateAsync(int id, UpsertExaminationRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<ExamDetailDto> UpdateQuestionsAsync(int id, UpdateExamQuestionsRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<ExamDetailDto> UpdateAssignmentsAsync(int id, UpdateExamAssignmentsRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task<ExamDetailDto> SetPublishStatusAsync(int id, PublishExaminationRequestDto request, int currentUserId, UserRole currentUserRole, CancellationToken ct);
    Task DeleteAsync(int id, int currentUserId, UserRole currentUserRole, CancellationToken ct);
}

public class ExaminationService(AppDbContext db) : IExaminationService
{
    public async Task<IReadOnlyList<ExamSummaryDto>> GetAllAsync(
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var query = db.Examinations.AsNoTracking().AsQueryable();

        if (currentUserRole == UserRole.Examiner)
        {
            query = query.Where(e => e.CreatedByUserId == currentUserId);
        }

        var now = DateTimeOffset.UtcNow;

        var rows = await query
            .OrderByDescending(e => e.CreatedAtUtc)
            .Select(e => new ExamSummaryDto
            {
                Id = e.Id,
                Title = e.Title,
                Description = e.Description,
                SubjectId = e.SubjectId,
                SubjectName = e.Subject.Name,
                SubjectCode = e.Subject.Code,
                CreatedByUserId = e.CreatedByUserId,
                CreatedByName = e.CreatedByUser.FullName,
                TotalMarks = e.TotalMarks,
                PassingMarks = e.PassingMarks,
                ScheduledStartUtc = e.ScheduledStartUtc,
                ScheduledEndUtc = e.ScheduledEndUtc,
                DurationMinutes = e.DurationMinutes,
                IsPublished = e.IsPublished,
                ResultsPublished = e.ResultsPublished,
                RequireAiProctoring = e.RequireAiProctoring,
                QuestionCount = e.ExamQuestions.Count,
                AssignedStudentCount = e.ExamAssignments.Count,
                AttemptCount = e.ExamAttempts.Count,
                CreatedAtUtc = e.CreatedAtUtc
            })
            .ToListAsync(ct);

        foreach (var item in rows)
        {
            item.ScheduleStatus = ComputeScheduleStatus(item.ScheduledStartUtc, item.ScheduledEndUtc, now);
        }

        return rows;
    }

    public async Task<ExamDetailDto> GetByIdAsync(
        int id,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.CreatedByUser)
            .Include(e => e.ExamQuestions)
                .ThenInclude(eq => eq.Question)
                    .ThenInclude(q => q.Subject)
            .Include(e => e.ExamAssignments)
                .ThenInclude(ea => ea.Student)
            .Include(e => e.ExamAttempts)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);

        var now = DateTimeOffset.UtcNow;

        return new ExamDetailDto
        {
            Id = exam.Id,
            Title = exam.Title,
            Description = exam.Description,
            Instructions = exam.Instructions,
            SubjectId = exam.SubjectId,
            SubjectName = exam.Subject.Name,
            SubjectCode = exam.Subject.Code,
            CreatedByUserId = exam.CreatedByUserId,
            CreatedByName = exam.CreatedByUser.FullName,
            TotalMarks = exam.TotalMarks,
            PassingMarks = exam.PassingMarks,
            ScheduledStartUtc = exam.ScheduledStartUtc,
            ScheduledEndUtc = exam.ScheduledEndUtc,
            DurationMinutes = exam.DurationMinutes,
            IsPublished = exam.IsPublished,
            ResultsPublished = exam.ResultsPublished,
            RequireAiProctoring = exam.RequireAiProctoring,
            ScheduleStatus = ComputeScheduleStatus(exam.ScheduledStartUtc, exam.ScheduledEndUtc, now),
            QuestionCount = exam.ExamQuestions.Count,
            AssignedStudentCount = exam.ExamAssignments.Count,
            AttemptCount = exam.ExamAttempts.Count,
            CreatedAtUtc = exam.CreatedAtUtc,
            Questions = exam.ExamQuestions
                .OrderBy(eq => eq.QuestionOrder)
                .Select(eq => new ExamQuestionDetailDto
                {
                    QuestionId = eq.QuestionId,
                    QuestionOrder = eq.QuestionOrder,
                    QuestionText = eq.Question.QuestionText,
                    Difficulty = eq.Question.Difficulty,
                    Marks = eq.Marks,
                    SubjectName = eq.Question.Subject.Name
                })
                .ToList(),
            AssignedStudents = exam.ExamAssignments
                .OrderBy(ea => ea.Student.FullName)
                .Select(ea => new EligibleStudentDto
                {
                    Id = ea.StudentId,
                    FullName = ea.Student.FullName,
                    Email = ea.Student.Email
                })
                .ToList()
        };
    }

    public async Task<IReadOnlyList<EligibleStudentDto>> GetEligibleStudentsAsync(CancellationToken ct)
    {
        return await db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Student && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new EligibleStudentDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email
            })
            .ToListAsync(ct);
    }

    public async Task<ExamDetailDto> CreateAsync(
        UpsertExaminationRequestDto request,
        int currentUserId,
        CancellationToken ct)
    {
        await ValidateScheduleAndSubjectAsync(request, ct);
        ValidateInlineQuestions(request.NewQuestions);

        var existingQuestions = await LoadValidatedQuestionsAsync(request.QuestionIds, ct);
        var distinctStudentIds = await ValidateStudentIdsAsync(request.StudentIds, ct);

        var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var createdQuestions = await CreateInlineQuestionsInBankAsync(
            request.SubjectId, request.NewQuestions, currentUserId, now, ct);

        var orderedQuestions = existingQuestions.Concat(createdQuestions).ToList();
        var totalMarks = orderedQuestions.Sum(q => q.Marks);
        ValidateMarksAndPublishState(totalMarks, request.PassingMarks, orderedQuestions.Count, request.IsPublished);

        var exam = new Examination
        {
            Title = request.Title.Trim(),
            Description = TrimOrNull(request.Description),
            Instructions = TrimOrNull(request.Instructions),
            SubjectId = request.SubjectId,
            CreatedByUserId = currentUserId,
            TotalMarks = totalMarks,
            PassingMarks = request.PassingMarks,
            ScheduledStartUtc = request.ScheduledStartUtc.ToUniversalTime(),
            ScheduledEndUtc = request.ScheduledEndUtc.ToUniversalTime(),
            DurationMinutes = request.DurationMinutes,
            IsPublished = request.IsPublished,
            ResultsPublished = request.ResultsPublished,
            RequireAiProctoring = request.RequireAiProctoring,
            CreatedAtUtc = now
        };

        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            exam.ExamQuestions.Add(new ExamQuestion
            {
                QuestionId = orderedQuestions[i].Id,
                QuestionOrder = i + 1,
                Marks = orderedQuestions[i].Marks
            });
        }

        foreach (var studentId in distinctStudentIds)
        {
            exam.ExamAssignments.Add(new ExamAssignment
            {
                StudentId = studentId,
                AssignedAtUtc = now
            });
        }

        db.Examinations.Add(exam);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await GetByIdAsync(exam.Id, currentUserId, UserRole.Administrator, ct);
    }

    public async Task<ExamDetailDto> UpdateAsync(
        int id,
        UpsertExaminationRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .Include(e => e.ExamQuestions)
            .Include(e => e.ExamAssignments)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);
        await ValidateScheduleAndSubjectAsync(request, ct);
        ValidateInlineQuestions(request.NewQuestions);

        var existingQuestionIds = exam.ExamQuestions.OrderBy(q => q.QuestionOrder).Select(q => q.QuestionId).ToList();
        var incomingQuestionIds = request.QuestionIds.Distinct().ToList();
        var questionsChanged = !existingQuestionIds.SequenceEqual(incomingQuestionIds) || request.NewQuestions.Count > 0;

        var hasAttempts = await db.ExamAttempts.AnyAsync(a => a.ExaminationId == id, ct);
        if (questionsChanged && hasAttempts)
        {
            throw new ConflictException("Cannot modify examination questions after students have started attempts.");
        }

        var existingQuestions = await LoadValidatedQuestionsAsync(request.QuestionIds, ct);
        var distinctStudentIds = await ValidateStudentIdsAsync(request.StudentIds, ct);

        var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var createdQuestions = await CreateInlineQuestionsInBankAsync(
            request.SubjectId, request.NewQuestions, currentUserId, now, ct);

        var orderedQuestions = existingQuestions.Concat(createdQuestions).ToList();
        var totalMarks = hasAttempts
            ? exam.ExamQuestions.Sum(eq => eq.Marks)
            : orderedQuestions.Sum(q => q.Marks);
        var questionCount = hasAttempts ? exam.ExamQuestions.Count : orderedQuestions.Count;
        ValidateMarksAndPublishState(totalMarks, request.PassingMarks, questionCount, request.IsPublished);

        exam.Title = request.Title.Trim();
        exam.Description = TrimOrNull(request.Description);
        exam.Instructions = TrimOrNull(request.Instructions);
        exam.SubjectId = request.SubjectId;
        exam.TotalMarks = totalMarks;
        exam.PassingMarks = request.PassingMarks;
        exam.ScheduledStartUtc = request.ScheduledStartUtc.ToUniversalTime();
        exam.ScheduledEndUtc = request.ScheduledEndUtc.ToUniversalTime();
        exam.DurationMinutes = request.DurationMinutes;
        exam.IsPublished = request.IsPublished;
        exam.ResultsPublished = request.ResultsPublished;
        exam.RequireAiProctoring = request.RequireAiProctoring;

        if (!hasAttempts)
        {
            ReplaceExamQuestions(exam, orderedQuestions);
        }

        ReplaceExamAssignments(exam, distinctStudentIds);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetByIdAsync(exam.Id, currentUserId, currentUserRole, ct);
    }

    public async Task<ExamDetailDto> UpdateQuestionsAsync(
        int id,
        UpdateExamQuestionsRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);

        if (await db.ExamAttempts.AnyAsync(a => a.ExaminationId == id, ct))
        {
            throw new ConflictException("Cannot modify examination questions after students have started attempts.");
        }

        var orderedQuestions = await LoadValidatedQuestionsAsync(request.QuestionIds, ct);
        var totalMarks = orderedQuestions.Sum(q => q.Marks);
        ValidateMarksAndPublishState(totalMarks, exam.PassingMarks, orderedQuestions.Count, exam.IsPublished);

        exam.TotalMarks = totalMarks;
        ReplaceExamQuestions(exam, orderedQuestions);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(exam.Id, currentUserId, currentUserRole, ct);
    }

    public async Task<ExamDetailDto> UpdateAssignmentsAsync(
        int id,
        UpdateExamAssignmentsRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .Include(e => e.ExamAssignments)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);

        var distinctStudentIds = await ValidateStudentIdsAsync(request.StudentIds, ct);
        ReplaceExamAssignments(exam, distinctStudentIds);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(exam.Id, currentUserId, currentUserRole, ct);
    }

    public async Task<ExamDetailDto> SetPublishStatusAsync(
        int id,
        PublishExaminationRequestDto request,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations
            .Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);

        ValidateMarksAndPublishState(exam.TotalMarks, exam.PassingMarks, exam.ExamQuestions.Count, request.IsPublished);

        exam.IsPublished = request.IsPublished;
        exam.ResultsPublished = request.ResultsPublished;

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(exam.Id, currentUserId, currentUserRole, ct);
    }

    public async Task DeleteAsync(
        int id,
        int currentUserId,
        UserRole currentUserRole,
        CancellationToken ct)
    {
        var exam = await db.Examinations.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException($"Examination with ID {id} was not found.");

        EnsureOwnership(exam, currentUserId, currentUserRole);

        if (await db.ExamAttempts.AnyAsync(a => a.ExaminationId == id, ct))
        {
            throw new ConflictException("Cannot delete an examination that already has student attempts.");
        }

        db.Examinations.Remove(exam);
        await db.SaveChangesAsync(ct);
    }

    private static void EnsureOwnership(Examination exam, int currentUserId, UserRole currentUserRole)
    {
        if (currentUserRole != UserRole.Administrator && exam.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You can only access or modify examinations that you created.");
        }
    }

    private static void ValidateInlineQuestions(IReadOnlyList<InlineExamQuestionDto> newQuestions)
    {
        foreach (var q in newQuestions)
        {
            QuestionService.ValidateMcqOptionsAndFields(q.QuestionText, q.Marks, q.Options);
        }
    }

    private async Task<List<Question>> CreateInlineQuestionsInBankAsync(
        int subjectId,
        IReadOnlyList<InlineExamQuestionDto> newQuestions,
        int currentUserId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (newQuestions.Count == 0)
        {
            return [];
        }

        var entities = newQuestions
            .Select(q => QuestionService.BuildQuestionEntity(
                subjectId,
                q.QuestionText,
                q.Difficulty,
                q.Marks,
                q.Options,
                currentUserId,
                now))
            .ToList();

        db.Questions.AddRange(entities);
        await db.SaveChangesAsync(ct);
        return entities;
    }

    private async Task ValidateScheduleAndSubjectAsync(UpsertExaminationRequestDto request, CancellationToken ct)
    {
        if (request.ScheduledEndUtc <= request.ScheduledStartUtc)
        {
            throw new BadRequestException("Scheduled end time must be strictly after scheduled start time.");
        }

        if (!await db.Subjects.AnyAsync(s => s.Id == request.SubjectId, ct))
        {
            throw new NotFoundException($"Subject with ID {request.SubjectId} was not found.");
        }
    }

    private async Task<List<Question>> LoadValidatedQuestionsAsync(IReadOnlyList<int> questionIds, CancellationToken ct)
    {
        var distinctIds = questionIds.Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return [];
        }

        var questions = await db.Questions
            .AsNoTracking()
            .Where(q => distinctIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);

        if (questions.Count != distinctIds.Count)
        {
            var missing = distinctIds.Where(id => !questions.ContainsKey(id));
            throw new NotFoundException($"Question ID(s) not found: {string.Join(", ", missing)}.");
        }

        return distinctIds.Select(id => questions[id]).ToList();
    }

    private async Task<List<int>> ValidateStudentIdsAsync(IReadOnlyList<int> studentIds, CancellationToken ct)
    {
        var distinctIds = studentIds.Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return [];
        }

        var validStudents = await db.Users
            .AsNoTracking()
            .Where(u => distinctIds.Contains(u.Id) && u.Role == UserRole.Student && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(ct);

        if (validStudents.Count != distinctIds.Count)
        {
            throw new BadRequestException("One or more assigned user IDs are invalid, inactive, or not Student accounts.");
        }

        return distinctIds;
    }

    private static void ValidateMarksAndPublishState(int totalMarks, int passingMarks, int questionCount, bool isPublished)
    {
        if (isPublished && questionCount == 0)
        {
            throw new BadRequestException("Cannot publish an examination with zero questions.");
        }

        if (passingMarks > totalMarks)
        {
            throw new BadRequestException($"Passing marks ({passingMarks}) cannot exceed total marks ({totalMarks}).");
        }
    }

    private void ReplaceExamQuestions(Examination exam, IReadOnlyList<Question> orderedQuestions)
    {
        var desiredOrderById = orderedQuestions
            .Select((q, index) => (q, Order: index + 1))
            .ToDictionary(x => x.q.Id, x => x);

        var toRemove = exam.ExamQuestions
            .Where(eq => !desiredOrderById.ContainsKey(eq.QuestionId))
            .ToList();

        if (toRemove.Count > 0)
        {
            db.ExamQuestions.RemoveRange(toRemove);
            foreach (var item in toRemove)
            {
                exam.ExamQuestions.Remove(item);
            }
        }

        var existingByQuestionId = exam.ExamQuestions.ToDictionary(eq => eq.QuestionId);
        foreach (var (questionId, (question, order)) in desiredOrderById)
        {
            if (existingByQuestionId.TryGetValue(questionId, out var existing))
            {
                existing.QuestionOrder = order;
                existing.Marks = question.Marks;
            }
            else
            {
                exam.ExamQuestions.Add(new ExamQuestion
                {
                    ExaminationId = exam.Id,
                    QuestionId = questionId,
                    QuestionOrder = order,
                    Marks = question.Marks
                });
            }
        }
    }

    private void ReplaceExamAssignments(Examination exam, IReadOnlyList<int> distinctStudentIds)
    {
        var desiredSet = distinctStudentIds.ToHashSet();
        var toRemove = exam.ExamAssignments.Where(ea => !desiredSet.Contains(ea.StudentId)).ToList();
        if (toRemove.Count > 0)
        {
            db.ExamAssignments.RemoveRange(toRemove);
            foreach (var item in toRemove)
            {
                exam.ExamAssignments.Remove(item);
            }
        }

        var existingSet = exam.ExamAssignments.Select(ea => ea.StudentId).ToHashSet();
        var now = DateTimeOffset.UtcNow;
        foreach (var studentId in distinctStudentIds)
        {
            if (!existingSet.Contains(studentId))
            {
                exam.ExamAssignments.Add(new ExamAssignment
                {
                    ExaminationId = exam.Id,
                    StudentId = studentId,
                    AssignedAtUtc = now
                });
            }
        }
    }

    public static string ComputeScheduleStatus(DateTimeOffset startUtc, DateTimeOffset endUtc, DateTimeOffset nowUtc)
    {
        if (nowUtc < startUtc) return "Upcoming";
        if (nowUtc < endUtc) return "Active";
        return "Completed";
    }

    private static string? TrimOrNull(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
