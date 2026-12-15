using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IAttemptService
{
    Task<IReadOnlyList<AssignedExamDto>> GetAssignedExamsAsync(int studentId, CancellationToken ct);
    Task<AttemptSessionDto> StartOrResumeAttemptAsync(int examinationId, int studentId, CancellationToken ct);
    Task<AttemptSessionDto> GetAttemptSessionAsync(int attemptId, int studentId, CancellationToken ct);
    Task<SaveAnswerResponseDto> SaveAnswerAsync(int attemptId, int studentId, SaveAnswerRequestDto request, CancellationToken ct);
    Task<SubmitAttemptResponseDto> SubmitAttemptAsync(int attemptId, int studentId, CancellationToken ct);
}

public class AttemptService(
    AppDbContext db,
    IEvaluationService evaluationService) : IAttemptService
{
    public async Task<IReadOnlyList<AssignedExamDto>> GetAssignedExamsAsync(int studentId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;

        // Lazily auto-finalize any expired in-progress attempts for this student before building the list.
        var expiredIds = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Status == AttemptStatus.InProgress && a.EffectiveEndUtc <= now)
            .Select(a => a.Id)
            .ToListAsync(ct);

        foreach (var attemptId in expiredIds)
        {
            await evaluationService.FinalizeAndEvaluateAttemptAsync(attemptId, AttemptStatus.AutoFinalized, ct);
        }

        var assignments = await db.ExamAssignments
            .AsNoTracking()
            .Where(ea => ea.StudentId == studentId && ea.Examination.IsPublished)
            .OrderBy(ea => ea.Examination.ScheduledStartUtc)
            .Select(ea => new
            {
                Exam = ea.Examination,
                SubjectName = ea.Examination.Subject.Name,
                SubjectCode = ea.Examination.Subject.Code,
                QuestionCount = ea.Examination.ExamQuestions.Count,
                Attempt = ea.Examination.ExamAttempts
                    .Where(a => a.StudentId == studentId)
                    .Select(a => new
                    {
                        a.Id,
                        a.Status,
                        a.EffectiveEndUtc
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        now = DateTimeOffset.UtcNow;

        return assignments.Select(item =>
        {
            var exam = item.Exam;
            string status;
            int? remainingSeconds = null;

            if (item.Attempt is not null)
            {
                status = item.Attempt.Status.ToString();
                if (item.Attempt.Status == AttemptStatus.InProgress)
                {
                    remainingSeconds = ComputeRemainingSeconds(item.Attempt.EffectiveEndUtc, now);
                }
            }
            else if (now < exam.ScheduledStartUtc)
            {
                status = "Upcoming";
            }
            else if (now < exam.ScheduledEndUtc)
            {
                status = "Available";
            }
            else
            {
                status = "Missed";
            }

            return new AssignedExamDto
            {
                ExaminationId = exam.Id,
                Title = exam.Title,
                Description = exam.Description,
                Instructions = exam.Instructions,
                SubjectName = item.SubjectName,
                SubjectCode = item.SubjectCode,
                TotalMarks = exam.TotalMarks,
                PassingMarks = exam.PassingMarks,
                ScheduledStartUtc = exam.ScheduledStartUtc,
                ScheduledEndUtc = exam.ScheduledEndUtc,
                DurationMinutes = exam.DurationMinutes,
                QuestionCount = item.QuestionCount,
                ResultsPublished = exam.ResultsPublished,
                RequireAiProctoring = exam.RequireAiProctoring,
                StudentExamStatus = status,
                AttemptId = item.Attempt?.Id,
                EffectiveEndUtc = item.Attempt?.EffectiveEndUtc,
                RemainingSeconds = remainingSeconds,
                ServerUtcNow = now
            };
        }).ToList();
    }

    public async Task<AttemptSessionDto> StartOrResumeAttemptAsync(int examinationId, int studentId, CancellationToken ct)
    {
        var exam = await db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examinationId, ct)
            ?? throw new NotFoundException($"Examination with ID {examinationId} was not found.");

        if (!exam.IsPublished)
        {
            throw new ForbiddenException("This examination is not published.");
        }

        var isAssigned = await db.ExamAssignments
            .AsNoTracking()
            .AnyAsync(ea => ea.ExaminationId == examinationId && ea.StudentId == studentId, ct);

        if (!isAssigned)
        {
            throw new ForbiddenException("You are not assigned to this examination.");
        }

        var existingAttempt = await db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId, ct);

        var now = DateTimeOffset.UtcNow;

        if (existingAttempt is not null)
        {
            if (existingAttempt.Status != AttemptStatus.InProgress)
            {
                throw new ConflictException("You have already completed this examination.");
            }

            if (now >= existingAttempt.EffectiveEndUtc)
            {
                await evaluationService.FinalizeAndEvaluateAttemptAsync(
                    existingAttempt.Id,
                    AttemptStatus.AutoFinalized,
                    ct);
                throw new ConflictException("Your examination deadline has expired and the attempt was automatically finalized.");
            }

            return await BuildSessionDtoAsync(existingAttempt.Id, ct);
        }

        if (now < exam.ScheduledStartUtc)
        {
            throw new BadRequestException("This examination has not started yet.");
        }

        if (now >= exam.ScheduledEndUtc)
        {
            throw new BadRequestException("The scheduled window for this examination has ended.");
        }

        var effectiveEndUtc = EvaluationService.ComputeEffectiveEndUtc(now, exam);

        var newAttempt = new ExamAttempt
        {
            ExaminationId = examinationId,
            StudentId = studentId,
            StartedAtUtc = now,
            EffectiveEndUtc = effectiveEndUtc,
            Status = AttemptStatus.InProgress
        };

        db.ExamAttempts.Add(newAttempt);
        try
        {
            await db.SaveChangesAsync(ct);
            return await BuildSessionDtoAsync(newAttempt.Id, ct);
        }
        catch (DbUpdateException)
        {
            // Handles concurrent start calls (e.g. React StrictMode double-mount or double-click).
            db.Entry(newAttempt).State = EntityState.Detached;
            var concurrentAttempt = await db.ExamAttempts
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId, ct);

            if (concurrentAttempt is null)
            {
                throw;
            }

            if (concurrentAttempt.Status != AttemptStatus.InProgress)
            {
                throw new ConflictException("You have already completed this examination.");
            }

            return await BuildSessionDtoAsync(concurrentAttempt.Id, ct);
        }
    }

    public async Task<AttemptSessionDto> GetAttemptSessionAsync(int attemptId, int studentId, CancellationToken ct)
    {
        var attempt = await LoadOwnedAttemptAsync(attemptId, studentId, ct);
        var now = DateTimeOffset.UtcNow;

        await EnsureAttemptActiveAsync(attempt, now, ct);
        return await BuildSessionDtoAsync(attempt.Id, ct);
    }

    public async Task<SaveAnswerResponseDto> SaveAnswerAsync(
        int attemptId,
        int studentId,
        SaveAnswerRequestDto request,
        CancellationToken ct)
    {
        var attempt = await LoadOwnedAttemptAsync(attemptId, studentId, ct);
        var now = DateTimeOffset.UtcNow;

        await EnsureAttemptActiveAsync(attempt, now, ct);

        var validQuestion = await db.ExamQuestions
            .AsNoTracking()
            .AnyAsync(eq => eq.ExaminationId == attempt.ExaminationId && eq.QuestionId == request.QuestionId, ct);

        if (!validQuestion)
        {
            throw new BadRequestException("The specified question does not belong to this examination.");
        }

        var validOption = await db.QuestionOptions
            .AsNoTracking()
            .AnyAsync(o => o.Id == request.SelectedOptionId && o.QuestionId == request.QuestionId, ct);

        if (!validOption)
        {
            throw new BadRequestException("The selected option does not belong to the specified question.");
        }

        var existingAnswer = await db.StudentAnswers
            .FirstOrDefaultAsync(sa => sa.ExamAttemptId == attemptId && sa.QuestionId == request.QuestionId, ct);

        if (existingAnswer is null)
        {
            existingAnswer = new StudentAnswer
            {
                ExamAttemptId = attemptId,
                QuestionId = request.QuestionId,
                SelectedOptionId = request.SelectedOptionId,
                UpdatedAtUtc = now
            };
            db.StudentAnswers.Add(existingAnswer);
        }
        else
        {
            existingAnswer.SelectedOptionId = request.SelectedOptionId;
            existingAnswer.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);

        return new SaveAnswerResponseDto
        {
            AttemptId = attemptId,
            QuestionId = request.QuestionId,
            SelectedOptionId = request.SelectedOptionId,
            UpdatedAtUtc = existingAnswer.UpdatedAtUtc,
            ServerUtcNow = now,
            RemainingSeconds = ComputeRemainingSeconds(attempt.EffectiveEndUtc, now)
        };
    }

    public async Task<SubmitAttemptResponseDto> SubmitAttemptAsync(int attemptId, int studentId, CancellationToken ct)
    {
        var attempt = await LoadOwnedAttemptAsync(attemptId, studentId, ct);
        var now = DateTimeOffset.UtcNow;

        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new ConflictException("This attempt has already been finalized.");
        }

        if (now >= attempt.EffectiveEndUtc)
        {
            await evaluationService.FinalizeAndEvaluateAttemptAsync(attemptId, AttemptStatus.AutoFinalized, ct);
            throw new ConflictException("Your examination time expired and the attempt has already been auto-finalized.");
        }

        await evaluationService.FinalizeAndEvaluateAttemptAsync(attemptId, AttemptStatus.Submitted, ct);

        var finalized = await db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
            .FirstAsync(a => a.Id == attemptId, ct);

        ExamResultDto? resultDto = null;
        if (finalized.Examination.ResultsPublished)
        {
            resultDto = await ResultService.ProjectDto(
                    db.ExamResults.AsNoTracking().Where(r => r.ExamAttemptId == attemptId))
                .FirstOrDefaultAsync(ct);
        }

        return new SubmitAttemptResponseDto
        {
            AttemptId = finalized.Id,
            ExaminationId = finalized.ExaminationId,
            Status = finalized.Status,
            SubmittedAtUtc = finalized.SubmittedAtUtc ?? DateTimeOffset.UtcNow,
            ResultsPublished = finalized.Examination.ResultsPublished,
            Result = resultDto
        };
    }

    private async Task<ExamAttempt> LoadOwnedAttemptAsync(int attemptId, int studentId, CancellationToken ct)
    {
        var attempt = await db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException($"Attempt with ID {attemptId} was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You are not authorized to access this examination attempt.");
        }

        return attempt;
    }

    private async Task EnsureAttemptActiveAsync(ExamAttempt attempt, DateTimeOffset now, CancellationToken ct)
    {
        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new ConflictException("This examination attempt has already been finalized.");
        }

        if (now >= attempt.EffectiveEndUtc)
        {
            await evaluationService.FinalizeAndEvaluateAttemptAsync(
                attempt.Id,
                AttemptStatus.AutoFinalized,
                ct);
            throw new ConflictException("Your examination time has expired and the attempt was automatically finalized.");
        }
    }

    private async Task<AttemptSessionDto> BuildSessionDtoAsync(int attemptId, CancellationToken ct)
    {
        var attempt = await db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
                .ThenInclude(e => e.Subject)
            .Include(a => a.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
                        .ThenInclude(q => q.Options)
            .Include(a => a.Answers)
            .FirstAsync(a => a.Id == attemptId, ct);

        var now = DateTimeOffset.UtcNow;
        var savedAnswers = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        var questions = attempt.Examination.ExamQuestions
            .OrderBy(eq => eq.QuestionOrder)
            .Select(eq => new AttemptQuestionDto
            {
                QuestionId = eq.QuestionId,
                QuestionOrder = eq.QuestionOrder,
                QuestionText = eq.Question.QuestionText,
                Difficulty = eq.Question.Difficulty,
                Marks = eq.Marks,
                SelectedOptionId = savedAnswers.TryGetValue(eq.QuestionId, out var optId) ? optId : null,
                Options = eq.Question.Options
                    .OrderBy(o => o.OptionOrder)
                    .Select(o => new AttemptOptionDto
                    {
                        Id = o.Id,
                        OptionText = o.OptionText,
                        OptionOrder = o.OptionOrder
                    })
                    .ToList()
            })
            .ToList();

        return new AttemptSessionDto
        {
            AttemptId = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            Title = attempt.Examination.Title,
            Instructions = attempt.Examination.Instructions,
            SubjectName = attempt.Examination.Subject.Name,
            TotalMarks = attempt.Examination.TotalMarks,
            PassingMarks = attempt.Examination.PassingMarks,
            StartedAtUtc = attempt.StartedAtUtc,
            EffectiveEndUtc = attempt.EffectiveEndUtc,
            ServerUtcNow = now,
            RemainingSeconds = ComputeRemainingSeconds(attempt.EffectiveEndUtc, now),
            Status = attempt.Status,
            RequireAiProctoring = attempt.Examination.RequireAiProctoring,
            Questions = questions
        };
    }

    private static int ComputeRemainingSeconds(DateTimeOffset effectiveEndUtc, DateTimeOffset nowUtc)
    {
        var seconds = (int)Math.Floor((effectiveEndUtc - nowUtc).TotalSeconds);
        return Math.Max(0, seconds);
    }
}
