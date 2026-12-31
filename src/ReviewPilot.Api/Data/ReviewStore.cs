using Microsoft.EntityFrameworkCore;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.Data;

public interface IReviewStore
{
    /// <summary>Stores one posted review: the pull request, the findings, the comments and the cost.</summary>
    Task SaveAsync(PullRequestJob job, IReadOnlyList<Finding> findings, ReviewRun run);

    /// <summary>Counts the reviews stored since midnight UTC, for this owner and in total.</summary>
    Task<ReviewCounts> CountTodayAsync(string owner);

    /// <summary>
    /// The commit (HeadSha) of this pull request's newest review, or null if it was never reviewed.
    /// </summary>
    Task<string?> LastReviewedShaAsync(string owner, string repo, int number);

    /// <summary>
    /// The rule id of every finding reported on this pull request so far, in all its reviews.
    /// A rule that was reported twice is in the list twice.
    /// </summary>
    Task<IReadOnlyList<string>> ReportedRulesAsync(string owner, string repo, int number);

    /// <summary>
    /// Stores how much is fixed, on every review of this pull request, so the dashboard can show it.
    /// Null means unknown, and removes the old numbers: they may no longer be true.
    /// </summary>
    Task SaveProgressAsync(PullRequestJob job, FixProgress? progress);
}

public sealed class ReviewStore(IDbContextFactory<ReviewPilotDb> dbFactory, TimeProvider time) : IReviewStore
{
    /// <summary>Pure mapping, kept apart so it can be tested without a database.</summary>
    public static StoredReview ToStoredReview(
        PullRequestJob job, IReadOnlyList<Finding> findings, ReviewRun run, string promptVersion, DateTimeOffset now) =>
        new()
        {
            Owner = job.Owner,
            Repo = job.Repo,
            PullRequestNumber = job.Number,
            HeadSha = job.HeadSha,
            Model = run.Model,
            PromptVersion = promptVersion,
            Summary = run.Result.Summary,
            InputTokens = run.InputTokens,
            OutputTokens = run.OutputTokens,
            DurationMs = (long)run.Duration.TotalMilliseconds,
            CreatedAt = now,
            Findings = [.. findings.Select(f => new StoredFinding
            {
                Path = f.Path, Line = f.Line, RuleId = f.RuleId, Message = f.Message,
            })],
            Comments = [.. run.Result.Comments.Select(c => new StoredComment
            {
                Path = c.Path, Line = c.Line, RuleId = c.RuleId, Body = c.Body, Suggestion = c.Suggestion,
            })],
        };

    public async Task SaveAsync(PullRequestJob job, IReadOnlyList<Finding> findings, ReviewRun run)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.Add(ToStoredReview(job, findings, run, ReviewPrompt.Version, time.GetUtcNow()));
        await db.SaveChangesAsync();
    }

    public async Task<ReviewCounts> CountTodayAsync(string owner)
    {
        var today = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        await using var db = await dbFactory.CreateDbContextAsync();
        var todaysReviews = db.Reviews.Where(r => r.CreatedAt >= today);

        var forOwner = await todaysReviews.CountAsync(r => r.Owner == owner);
        var total = await todaysReviews.CountAsync();

        return new ReviewCounts(forOwner, total);
    }

    public async Task<IReadOnlyList<string>> ReportedRulesAsync(string owner, string repo, int number)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Reviews
            .Where(r => r.Owner == owner && r.Repo == repo && r.PullRequestNumber == number)
            .SelectMany(r => r.Findings)
            .Select(f => f.RuleId)
            .ToListAsync();
    }

    public async Task SaveProgressAsync(PullRequestJob job, FixProgress? progress)
    {
        int? fixedCount = progress?.Fixed, reportedCount = progress?.Reported;
        await using var db = await dbFactory.CreateDbContextAsync();
        // One UPDATE statement, without loading the reviews first.
        await db.Reviews
            .Where(r => r.Owner == job.Owner && r.Repo == job.Repo && r.PullRequestNumber == job.Number)
            .ExecuteUpdateAsync(set => set
                .SetProperty(r => r.FixedCount, fixedCount)
                .SetProperty(r => r.ReportedCount, reportedCount));
    }

    public async Task<string?> LastReviewedShaAsync(string owner, string repo, int number)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var result = await db.Reviews.Where(x => x.Owner == owner && x.Repo == repo && x.PullRequestNumber == number).OrderByDescending(x => x.CreatedAt).Select(x => x.HeadSha).FirstOrDefaultAsync();
        return result;
    }
}
