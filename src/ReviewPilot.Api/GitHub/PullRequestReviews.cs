using Octokit;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.GitHub;

public interface IPullRequestReviews
{
    /// <summary>Posts the review: its body plus one inline comment per finding.</summary>
    /// <param name="isFollowUp">True if the pull request was reviewed before, so this covers only new lines.</param>
    /// <param name="progress">What is fixed of the issues reported before. Null if that isn't known.</param>
    Task PostAsync(PullRequestJob job, ReviewResult review, bool isFollowUp, FixProgress? progress);

    /// <summary>
    /// Says on the pull request how many issues are fixed. Does nothing if none are,
    /// or if the last message had the same numbers.
    /// </summary>
    Task PostProgressAsync(PullRequestJob job, FixProgress progress);

    /// <summary>
    /// Says on the pull request that the daily limit is reached. Does nothing if the message
    /// was already posted there today.
    /// </summary>
    Task PostLimitNoticeAsync(PullRequestJob job);
}

/// <summary>
/// The body of POST /repos/{owner}/{repo}/pulls/{number}/reviews.
/// Octokit's JSON serializer writes these names in snake_case (commit_id, ...).
/// </summary>
public sealed record ReviewRequest(
    string CommitId, string Event, string Body, IReadOnlyList<ReviewRequestComment> Comments);

/// <param name="Side">"RIGHT" is the new version of the file, where Roslyn's lines are.</param>
public sealed record ReviewRequestComment(string Path, int Line, string Side, string Body);

public sealed class OctokitPullRequestReviews(GitHubAppAuth auth, TimeProvider time) : IPullRequestReviews
{
    public static ReviewRequest BuildRequest(
        PullRequestJob job, ReviewResult review, bool isFollowUp, FixProgress? progress = null) =>
        new(
            // The commit the lines belong to. If the author pushed since, GitHub still
            // knows where these lines were.
            CommitId: job.HeadSha,
            // COMMENT only: ReviewPilot never approves a PR or requests changes.
            Event: "COMMENT",
            Body: ReviewFormatter.ReviewBody(review, isFollowUp, progress),
            Comments: [.. review.Comments.Select(c =>
                new ReviewRequestComment(c.Path, c.Line, "RIGHT", ReviewFormatter.CommentBody(c)))]);

    public async Task PostAsync(PullRequestJob job, ReviewResult review, bool isFollowUp, FixProgress? progress)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        await SendAsync(client, job, BuildRequest(job, review, isFollowUp, progress));
    }

    public async Task PostProgressAsync(PullRequestJob job, FixProgress progress)
    {
        if (ReviewFormatter.FixedBody(progress) is not { } body)
            return;

        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        var posted = await GetPostedAsync(client, job);
        if (FixNotice.AlreadySaid(posted, await auth.GetBotLoginAsync(), progress))
            return;

        await SendAsync(client, job, new ReviewRequest(job.HeadSha, "COMMENT", body, []));
    }

    public async Task PostLimitNoticeAsync(PullRequestJob job)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        var posted = await GetPostedAsync(client, job);
        if (LimitNotice.PostedToday(posted, await auth.GetBotLoginAsync(), time.GetUtcNow()))
            return;

        // A review with only a text: the app needs no extra permission for it.
        await SendAsync(client, job, new ReviewRequest(job.HeadSha, "COMMENT", ReviewFormatter.LimitBody(), []));
    }

    /// <summary>All reviews on the pull request, by anyone.</summary>
    public static async Task<IReadOnlyList<PostedReview>> GetPostedAsync(IGitHubClient client, PullRequestJob job)
    {
        var reviews = await client.PullRequest.Review.GetAll(job.Owner, job.Repo, job.Number);
        // GitHub has no user for a deleted account, and no text for an approval without a comment.
        return [.. reviews.Select(r => new PostedReview(r.User?.Login ?? "", r.Body ?? "", r.SubmittedAt))];
    }

    private static async Task SendAsync(IGitHubClient client, PullRequestJob job, ReviewRequest request)
    {
        // Octokit's DraftPullRequestReviewComment only supports the old "position" (an
        // offset inside the diff). GitHub now recommends line + side, so we post the request
        // ourselves through Octokit's connection: same auth, same JSON conventions.
        await client.Connection.Post<PullRequestReview>(
            ApiUrls.PullRequestReviews(job.Owner, job.Repo, job.Number),
            request,
            "application/vnd.github+json",
            "application/json",
            new Dictionary<string, string>(),
            CancellationToken.None);
    }
}
