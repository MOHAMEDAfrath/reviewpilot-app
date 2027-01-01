namespace ReviewPilot.Api.GitHub;

/// <summary>One attempt by GitHub to send us a webhook.</summary>
/// <param name="Id">Different for every attempt. This is what we ask GitHub to resend.</param>
/// <param name="Guid">The same for every attempt to send the same event.</param>
public sealed record WebhookDelivery(
    long Id, string Guid, DateTimeOffset DeliveredAt, int StatusCode, string Event, string? Action)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}

public static class MissedDeliveries
{
    /// <summary>After this many failed attempts we stop, so a broken delivery isn't resent forever.</summary>
    public const int MaxAttempts = 3;

    /// <summary>
    /// Chooses which deliveries to resend: opened and reopened pull requests, and pushes
    /// to them (GitHub calls that action "synchronize"), where every attempt failed.
    /// Returns the id of the newest attempt for each one.
    /// </summary>
    public static IReadOnlyList<long> Select(IEnumerable<WebhookDelivery> deliveries)
    {
        var ids = deliveries.Where(x => x.Event == "pull_request" && x.Action is "opened" or "reopened" or "synchronize").
            GroupBy(y => y.Guid).
            Where(z => !z.Any(x => x.Succeeded) && z.Count() < MaxAttempts).
            Select(k => k.MaxBy(d => d.DeliveredAt)!.Id)
            ;
        return [.. ids];
    }
}
