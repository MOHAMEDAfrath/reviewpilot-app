namespace ReviewPilot.Api.GitHub;

/// <summary>
/// Runs once when the app starts. The free server sleeps when idle and wakes too slowly for
/// GitHub, so the webhook that woke it has usually failed: ask GitHub to send it again.
/// </summary>
public sealed class MissedDeliveryChecker(
    IWebhookDeliveries deliveries, TimeProvider time, ILogger<MissedDeliveryChecker> logger) : BackgroundService
{
    // GitHub gives up after 10 seconds, so by then every webhook sent before we started has a result.
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(15);

    // GitHub can't resend anything older.
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(StartDelay, time, stoppingToken);
        await CheckAsync(stoppingToken);
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            var recent = await deliveries.ListAsync(time.GetUtcNow() - MaxAge, cancellationToken);
            var missed = MissedDeliveries.Select(recent);
            logger.LogInformation(
                "Checked {Total} webhook deliveries, {Missed} to resend", recent.Count, missed.Count);

            foreach (var id in missed)
                await ResendAsync(id, cancellationToken);
        }
        // An exception that escapes a BackgroundService stops the whole app.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not check for missed webhook deliveries");
        }
    }

    private async Task ResendAsync(long id, CancellationToken cancellationToken)
    {
        try
        {
            await deliveries.ResendAsync(id, cancellationToken);
            logger.LogInformation("Asked GitHub to resend delivery {DeliveryId}", id);
        }
        // One refused delivery must not stop the others.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not resend delivery {DeliveryId}", id);
        }
    }
}
