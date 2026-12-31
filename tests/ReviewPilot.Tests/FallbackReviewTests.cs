using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class FallbackReviewTests
{
    [Fact]
    public void Every_finding_becomes_a_comment_with_roslyns_message()
    {
        var review = FallbackReview.From(
        [
            new Finding("src/Order.cs", 12, "RP0006", "'First' can give null"),
            new Finding("src/Basket.cs", 3, "CA2200", "Re-throwing changes the stack"),
        ]);

        Assert.Equal(FallbackReview.Summary, review.Summary);
        Assert.Equal(
        [
            new ReviewComment("src/Order.cs", 12, "RP0006", "'First' can give null", null),
            new ReviewComment("src/Basket.cs", 3, "CA2200", "Re-throwing changes the stack", null),
        ], review.Comments);
    }

    [Fact]
    public void Nothing_found_gives_no_comments()
    {
        var review = FallbackReview.From([]);

        Assert.Equal(FallbackReview.Summary, review.Summary);
        Assert.Empty(review.Comments);
    }

    [Fact]
    public void A_message_cannot_notify_github_users()
    {
        var review = FallbackReview.From([new Finding("Order.cs", 1, "RP0001", "Ask @octocat")]);

        // Ordinal: the default comparison ignores the invisible character.
        Assert.DoesNotContain("@octocat", Assert.Single(review.Comments).Body, StringComparison.Ordinal);
    }
}
