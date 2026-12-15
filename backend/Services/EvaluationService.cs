using ExamSphere.Api.Data;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IEvaluationService
{
    Task<ExamResult> FinalizeAndEvaluateAttemptAsync(int attemptId, AttemptStatus finalStatus, CancellationToken ct);
}

/// <summary>
/// Server-side grading and deadline calculation engine. Prevents duplicate submissions and duplicate results.
/// </summary>
public class EvaluationService(AppDbContext db) : IEvaluationService
{
    public static DateTimeOffset ComputeEffectiveEndUtc(DateTimeOffset startedAtUtc, Examination exam)
    {
        if (!exam.DurationMinutes.HasValue)
        {
            return exam.ScheduledEndUtc;
        }

        var durationDeadline = startedAtUtc.AddMinutes(exam.DurationMinutes.Value);
        return durationDeadline < exam.ScheduledEndUtc ? durationDeadline : exam.ScheduledEndUtc;
    }

    public async Task<ExamResult> FinalizeAndEvaluateAttemptAsync(
        int attemptId,
        AttemptStatus finalStatus,
        CancellationToken ct)
    {
        if (finalStatus == AttemptStatus.InProgress)
        {
            throw new ArgumentException("Final status must be Submitted or AutoFinalized.", nameof(finalStatus));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var attempt = await db.ExamAttempts
            .Include(a => a.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
                        .ThenInclude(q => q.Options)
            .Include(a => a.Answers)
            .Include(a => a.Result)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException($"Attempt with ID {attemptId} was not found.");

        if (attempt.Status != AttemptStatus.InProgress || attempt.Result is not null)
        {
            if (finalStatus == AttemptStatus.Submitted)
            {
                throw new ConflictException("This attempt has already been finalized.");
            }

            // Background auto-finalization encountered an attempt already finalized concurrently.
            return attempt.Result!;
        }

        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
        var obtainedMarks = 0;

        foreach (var examQuestion in attempt.Examination.ExamQuestions)
        {
            if (!answersByQuestion.TryGetValue(examQuestion.QuestionId, out var selectedOptionId))
            {
                // Unanswered questions receive 0 marks by default.
                continue;
            }

            var correctOption = examQuestion.Question.Options.FirstOrDefault(o => o.IsCorrect);
            if (correctOption is not null && correctOption.Id == selectedOptionId)
            {
                obtainedMarks += examQuestion.Marks;
            }
        }

        var totalMarks = attempt.Examination.TotalMarks;
        var percentage = totalMarks > 0
            ? Math.Round((decimal)obtainedMarks * 100m / totalMarks, 2)
            : 0m;
        var now = DateTimeOffset.UtcNow;

        attempt.Status = finalStatus;
        attempt.SubmittedAtUtc = finalStatus == AttemptStatus.AutoFinalized && attempt.EffectiveEndUtc < now
            ? attempt.EffectiveEndUtc
            : now;

        var result = new ExamResult
        {
            ExamAttemptId = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            StudentId = attempt.StudentId,
            ObtainedMarks = obtainedMarks,
            TotalMarks = totalMarks,
            Percentage = percentage,
            IsPassed = obtainedMarks >= attempt.Examination.PassingMarks,
            EvaluatedAtUtc = now
        };

        db.ExamResults.Add(result);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return result;
    }
}
