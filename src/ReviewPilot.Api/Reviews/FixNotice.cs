namespace ReviewPilot.Api.Reviews;

public static class FixNotice
{
    /// <summary>
    /// True if our bot's last message about fixed issues has the same numbers,
    /// so a push that fixes nothing more doesn't repeat it.
    /// </summary>
    public static bool AlreadySaid(IEnumerable<PostedReview> reviews, string botLogin, FixProgress progress)
    {
        var last = reviews
            .Where(r => r.Author == botLogin && r.Body.Contains(ReviewFormatter.FixedMarkerStart))
            .MaxBy(r => r.SubmittedAt);

        return last is not null && last.Body.Contains(ReviewFormatter.FixedMarker(progress));
    }
}
