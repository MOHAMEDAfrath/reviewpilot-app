using System.Text.Json;
using Octokit.Internal;
using ReviewPilot.Api.GitHub;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class PullRequestReviewsTests
{
    private static readonly PullRequestJob Job = new(987, "octocat", "test-repo", 42, "opened", "abc123");

    private static readonly ReviewResult Review = new(
        "Adds order saving.",
        [new ReviewComment("src/Order.cs", 18, "CA2200", "throw ex; resets the stack trace.", "            throw;")]);

    [Fact]
    public void Request_is_a_comment_only_review_on_the_head_commit()
    {
        var request = OctokitPullRequestReviews.BuildRequest(Job, Review, false);

        Assert.Equal("abc123", request.CommitId);
        Assert.Equal("COMMENT", request.Event); // never APPROVE or REQUEST_CHANGES
        Assert.Equal(ReviewFormatter.ReviewBody(Review, false), request.Body);
    }

    [Fact]
    public void Each_comment_goes_on_its_line_in_the_new_file()
    {
        var comment = Assert.Single(OctokitPullRequestReviews.BuildRequest(Job, Review, false).Comments);

        Assert.Equal(
            new ReviewRequestComment("src/Order.cs", 18, "RIGHT", ReviewFormatter.CommentBody(Review.Comments[0])),
            comment);
    }

    [Fact]
    public void Octokit_sends_the_field_names_GitHub_expects()
    {
        // The same serializer Octokit's Connection uses for request bodies.
        var json = new SimpleJsonSerializer().Serialize(OctokitPullRequestReviews.BuildRequest(Job, Review, false));

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("abc123", root.GetProperty("commit_id").GetString());
        Assert.Equal("COMMENT", root.GetProperty("event").GetString());
        var comment = root.GetProperty("comments")[0];
        Assert.Equal("src/Order.cs", comment.GetProperty("path").GetString());
        Assert.Equal(18, comment.GetProperty("line").GetInt32());
        Assert.Equal("RIGHT", comment.GetProperty("side").GetString());
    }
}
