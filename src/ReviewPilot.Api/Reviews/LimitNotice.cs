namespace ReviewPilot.Api.Reviews;

/// <summary>A review that is already on the pull request, by us or by anyone else.</summary>
/// <param name="Author">The GitHub login. An app's login ends in "[bot]".</param>
public sealed record PostedReview(string Author, string Body, DateTimeOffset SubmittedAt);

public static class LimitNotice
{
    /// <summary>
    /// True if our bot already posted the limit message on this pull request today (UTC),
    /// so several pushes on one day don't get the same message again and again.
    /// </summary>
    public static bool PostedToday(IEnumerable<PostedReview> reviews, string botLogin, DateTimeOffset now)
    {
        return reviews.Any(x => x.Author == botLogin && x.Body.Contains(ReviewFormatter.LimitMarker) && x.SubmittedAt.UtcDateTime.Date == now.UtcDateTime.Date);
    }
}
