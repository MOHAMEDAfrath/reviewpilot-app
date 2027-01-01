using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class MissedDeliveriesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Resends_an_opened_pull_request_that_failed()
    {
        Assert.Equal([1L], MissedDeliveries.Select([Attempt(1, "a", 504)]));
    }

    [Theory]
    [InlineData("synchronize")]
    [InlineData("reopened")]
    public void Resends_a_push_or_reopening_that_failed(string action)
    {
        var delivery = Attempt(1, "a", 504) with { Action = action };

        Assert.Equal([1L], MissedDeliveries.Select([delivery]));
    }

    [Fact]
    public void Leaves_out_a_delivery_that_arrived()
    {
        Assert.Empty(MissedDeliveries.Select([Attempt(1, "a", 202)]));
    }

    [Fact]
    public void Leaves_out_a_failed_attempt_when_a_later_one_arrived()
    {
        Assert.Empty(MissedDeliveries.Select([Attempt(2, "a", 202, minute: 5), Attempt(1, "a", 504)]));
    }

    [Theory]
    [InlineData("pull_request", "closed")]
    [InlineData("issues", "opened")]
    [InlineData("issues", "synchronize")] // not a real event, but it catches a missing pair of brackets
    [InlineData("push", null)]
    public void Leaves_out_events_we_do_not_review(string eventName, string? action)
    {
        var delivery = Attempt(1, "a", 504) with { Event = eventName, Action = action };

        Assert.Empty(MissedDeliveries.Select([delivery]));
    }

    [Fact]
    public void Resends_only_the_newest_attempt()
    {
        Assert.Equal([2L], MissedDeliveries.Select([Attempt(1, "a", 504), Attempt(2, "a", 504, minute: 5)]));
        Assert.Equal([2L], MissedDeliveries.Select([Attempt(2, "a", 504, minute: 5), Attempt(1, "a", 504)]));
    }

    [Fact]
    public void Gives_up_after_three_attempts()
    {
        Assert.Empty(MissedDeliveries.Select(
            [Attempt(1, "a", 504), Attempt(2, "a", 504, minute: 5), Attempt(3, "a", 504, minute: 10)]));
    }

    [Fact]
    public void Looks_at_each_event_separately()
    {
        var ids = MissedDeliveries.Select([Attempt(1, "a", 504), Attempt(2, "b", 202), Attempt(3, "c", 504)]);

        Assert.Equal([1L, 3L], ids.Order());
    }

    private static WebhookDelivery Attempt(long id, string guid, int statusCode, int minute = 0) =>
        new(id, guid, Noon.AddMinutes(minute), statusCode, "pull_request", "opened");
}
