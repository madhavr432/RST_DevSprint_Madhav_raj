using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.BackgroundServices;

/// <summary>
/// Periodically sweeps and automatically finalizes any in-progress exam attempts whose effective deadline has passed.
/// Ensures server-side finalization even if the student closes the browser or loses connectivity.
/// </summary>
public class AttemptAutoFinalizationBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<AttemptAutoFinalizationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await FinalizeExpiredAttemptsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error while running automatic attempt finalization sweep.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task FinalizeExpiredAttemptsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var evaluationService = scope.ServiceProvider.GetRequiredService<IEvaluationService>();

        var now = DateTimeOffset.UtcNow;
        var expiredAttemptIds = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.Status == AttemptStatus.InProgress && a.EffectiveEndUtc <= now)
            .Select(a => a.Id)
            .ToListAsync(ct);

        foreach (var attemptId in expiredAttemptIds)
        {
            try
            {
                await evaluationService.FinalizeAndEvaluateAttemptAsync(
                    attemptId,
                    AttemptStatus.AutoFinalized,
                    ct);
                logger.LogInformation("Auto-finalized expired ExamAttempt {AttemptId} at {UtcNow}.", attemptId, now);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to auto-finalize ExamAttempt {AttemptId}.", attemptId);
            }
        }
    }
}
