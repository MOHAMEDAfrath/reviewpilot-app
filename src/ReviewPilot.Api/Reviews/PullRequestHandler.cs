using Microsoft.Extensions.Options;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Api.Reviews;

public interface IPullRequestHandler
{
    Task HandleAsync(PullRequestJob job);
}

public sealed class PullRequestHandler(
    IPullRequestSourceFiles sourceFiles,
    IPullRequestChanges changes,
    IRoslynReviewer roslyn,
    IPullRequestDiffs diffs,
    IPullRequestReviewer reviewer,
    IPullRequestReviews reviews,
    IReviewStore store,
    IOptions<ReviewLimitOptions> limits,
    ILogger<PullRequestHandler> logger) : IPullRequestHandler
{
    /// <summary>More comments than this would hide the important ones, and make Gemini's answer too long.</summary>
    public const int MaxFindings = 20;

    /// <summary>GitHub's name for "new commits were pushed to the pull request".</summary>
    private const string Push = "synchronize";

    /// <summary>GitHub sends no event for commits pushed to a closed pull request, so this one has to catch up.</summary>
    private const string Reopened = "reopened";

    /// <summary>
    /// Reviews a pull request when it is opened, and after each push (or when it is reopened)
    /// only the lines that are new since the last review. Roslyn finds the issues on those lines,
    /// one Gemini call explains them (none if nothing was found), Roslyn checks the suggested fixes, the result is posted as a GitHub review and then stored.
    /// If Gemini fails, the review has Roslyn's own messages instead.
    /// Does nothing for other actions, or when today's limit is reached.
    /// </summary>
    public async Task HandleAsync(PullRequestJob job)
    {
        // Check first, then do the expensive work.
        if (job.Action is not ("opened" or Push or Reopened))
            return;

        // The same event can arrive twice, because missed webhooks are resent.
        var lastSha = await store.LastReviewedShaAsync(job.Owner, job.Repo, job.Number);
        if (lastSha == job.HeadSha || (lastSha is not null && job.Action == "opened"))
        {
            LogSkipped(job, "it already has a review");
            return;
        }

        // Several quick pushes: only the newest one is worth a review.
        if (job.Action is Push or Reopened && await changes.GetHeadShaAsync(job) != job.HeadSha)
        {
            LogSkipped(job, "there is a newer push");
            return;
        }

        // The worker runs one job at a time, so no other review can slip in after this check.
        var today = await store.CountTodayAsync(job.Owner);
        if (limits.Value.IsReached(today))
        {
            logger.LogWarning(
                "Skipped {Owner}/{Repo}#{Number}: daily limit reached ({ForOwner} for this owner, {Total} in total)",
                job.Owner, job.Repo, job.Number, today.ForOwner, today.Total);
            await PostLimitNoticeAsync(job);
            return;
        }

        var files = await sourceFiles.GetAsync(job);
        IReadOnlyDictionary<string, IReadOnlySet<int>>? newLines = null;
        if (lastSha is not null)
        {
            newLines = await NewLinesAsync(job, lastSha);
            if (newLines is null)
            {
                LogSkipped(job, "its history was rewritten, so new lines can't be told from old ones");
                return;
            }
        }

        // Everything in the pull request: after a push, the old lines show what is fixed.
        var allFindings = await roslyn.AnalyzeAsync(files);
        var findings = MostSerious(newLines is null ? allFindings : OnNewLines(allFindings, newLines));
        var progress = newLines is null ? null : await FixProgressAsync(job, files, allFindings, findings);

        if (newLines is not null && findings.Count == 0)
        {
            LogSkipped(job, "nothing found in the new lines");
            if (progress is not null)
                await reviews.PostProgressAsync(job, progress);
            await store.SaveProgressAsync(job, progress);
            return;
        }

        // Without findings there is nothing to explain, so save the Gemini call.
        var run = findings.Count == 0
            ? new ReviewRun(FallbackReview.NothingFound, FallbackReview.Model, 0, 0, TimeSpan.Zero)
            : await ReviewOrFallbackAsync(job, await diffs.GetAsync(job), findings);

        // One click on GitHub puts a fix into the code, so only post fixes that work.
        var checkedReview = await SuggestionChecker.RemoveBrokenAsync(run.Result, files, roslyn);
        LogDroppedFixes(job, run.Result, checkedReview);
        run = run with { Result = checkedReview };

        await reviews.PostAsync(job, run.Result, isFollowUp: lastSha is not null, progress);

        // Saved after posting: if saving fails, the review is still on GitHub and the worker
        // logs the error. No retry, so a pull request is never reviewed twice.
        await store.SaveAsync(job, findings, run);
        if (newLines is not null)
            await store.SaveProgressAsync(job, progress); // after saving, so the new review gets the numbers too
    }

    /// <summary>
    /// Gemini's review, or Roslyn's own messages if Gemini fails after its retries. This is here and
    /// not in <see cref="GeminiReviewer"/>, because the eval must still see when Gemini fails.
    /// </summary>
    private async Task<ReviewRun> ReviewOrFallbackAsync(PullRequestJob job, string diff, IReadOnlyList<Finding> findings)
    {
        try
        {
            return await reviewer.ReviewAsync(diff, findings);
        }
        // Any error: whatever went wrong with Gemini, the findings are still good.
        catch (Exception ex)
        {
            logger.LogError(ex, "Gemini failed for {Owner}/{Repo}#{Number}; using Roslyn's own messages",
                job.Owner, job.Repo, job.Number);
            return new ReviewRun(FallbackReview.From(findings), FallbackReview.Model, 0, 0, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// The lines changed since the last review. After a rebase or force push that commit is no longer
    /// in the branch, so later pushes are compared with the commit just before them instead.
    /// Null if that doesn't work either: this push is the one that rewrote the history.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlySet<int>>?> NewLinesAsync(PullRequestJob job, string lastSha) =>
        await changes.GetChangedLinesAsync(job, lastSha)
        ?? (job.Before is null ? null : await changes.GetChangedLinesAsync(job, job.Before));

    /// <summary>
    /// The findings on lines that are new. Roslyn reports only on the pull request's own lines, so
    /// other people's code, brought in by merging main into the branch, isn't in the list at all.
    /// </summary>
    public static IReadOnlyList<Finding> OnNewLines(
        IReadOnlyList<Finding> findings, IReadOnlyDictionary<string, IReadOnlySet<int>> newLines) =>
        [.. findings.Where(f => newLines.TryGetValue(f.Path, out var lines) && lines.Contains(f.Line))];

    /// <summary>
    /// How many of the reported issues are fixed, counting this review's new ones as reported.
    /// Null if the pull request may have more files than we read: an issue in a file that
    /// was left out would look fixed.
    /// </summary>
    private async Task<FixProgress?> FixProgressAsync(
        PullRequestJob job, IReadOnlyList<SourceFile> files,
        IReadOnlyList<Finding> allFindings, IReadOnlyList<Finding> newFindings)
    {
        if (files.Count >= OctokitPullRequestSourceFiles.MaxFiles)
            return null;

        var before = await store.ReportedRulesAsync(job.Owner, job.Repo, job.Number);
        return FixProgress.Compare(
            [.. before, .. newFindings.Select(f => f.RuleId)],
            [.. allFindings.Select(f => f.RuleId)]);
    }

    /// <summary>Without this message, a skipped pull request looks as if the app were broken.</summary>
    private async Task PostLimitNoticeAsync(PullRequestJob job)
    {
        try
        {
            await reviews.PostLimitNoticeAsync(job);
        }
        // Only a courtesy: the pull request is skipped either way.
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not post the limit message on {Owner}/{Repo}#{Number}",
                job.Owner, job.Repo, job.Number);
        }
    }

    private void LogSkipped(PullRequestJob job, string reason) =>
        logger.LogInformation(
            "Skipped {Owner}/{Repo}#{Number} at {Sha}: {Reason}", job.Owner, job.Repo, job.Number, job.HeadSha, reason);

    private void LogDroppedFixes(PullRequestJob job, ReviewResult before, ReviewResult after)
    {
        // RemoveBrokenAsync keeps every comment in its place.
        foreach (var (was, now) in before.Comments.Zip(after.Comments))
        {
            if (was.Suggestion != now.Suggestion)
                logger.LogWarning(
                    "Dropped a fix that doesn't work: {RuleId} on {Path}:{Line} in {Owner}/{Repo}#{Number}",
                    was.RuleId, was.Path, was.Line, job.Owner, job.Repo, job.Number);
        }
    }

    /// <summary>The most serious findings, at most <see cref="MaxFindings"/>, in their original order.</summary>
    public static IReadOnlyList<Finding> MostSerious(IReadOnlyList<Finding> findings)
    {
        // OrderByDescending is stable: equally serious findings keep the order of the files.
        var keep = findings.OrderByDescending(f => RuleSeverity.For(f.RuleId)).Take(MaxFindings).ToHashSet();
        return [.. findings.Where(keep.Contains)];
    }
}
