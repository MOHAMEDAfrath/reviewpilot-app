namespace ReviewPilot.Api.Reviews;

/// <summary>Takes jobs off the queue one at a time, after the webhook has had its 202.</summary>
public sealed class ReviewWorker(
    ReviewQueue queue, IPullRequestHandler handler, ILogger<ReviewWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await handler.HandleAsync(job);
            }
            catch (Exception ex)
            {
                // One failed job must not stop the worker.
                logger.LogError(ex, "Failed to handle {Owner}/{Repo}#{Number}",
                    job.Owner, job.Repo, job.Number);
            }
        }
    }
}
