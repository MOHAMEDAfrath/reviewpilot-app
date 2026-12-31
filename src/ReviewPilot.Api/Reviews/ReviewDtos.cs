using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Data;

namespace ReviewPilot.Api.Reviews;

// What the dashboard sees. Entities never leave the API, so the table can change
// without breaking the JSON contract (the same reason controllers return DTOs).

/// <summary>One row in the review list.</summary>
public sealed record ReviewSummary(
    long Id, string Owner, string Repo, int PullRequestNumber, string HeadSha, string Model,
    DateTimeOffset CreatedAt, int FindingCount, int CommentCount,
    long InputTokens, long OutputTokens, long DurationMs, FixProgress? Fixes)
{
    public static ReviewSummary From(StoredReview r) => new(
        r.Id, r.Owner, r.Repo, r.PullRequestNumber, r.HeadSha, r.Model, r.CreatedAt,
        r.Findings.Count, r.Comments.Count, r.InputTokens, r.OutputTokens, r.DurationMs, FixesOf(r));

    /// <summary>What is fixed in the whole pull request, or null if that isn't known.</summary>
    public static FixProgress? FixesOf(StoredReview r) =>
        r is { FixedCount: { } gone, ReportedCount: { } reported } ? new FixProgress(gone, reported) : null;
}

/// <summary>
/// A page of the review list, newest first. The totals count every review the user may see,
/// not only the ones on this page.
/// </summary>
public sealed record ReviewPage(
    IReadOnlyList<ReviewSummary> Items, int Page, int PageSize,
    int TotalCount, int TotalWithFindings, int TotalFindings);

public sealed record FindingDto(string Path, int Line, string RuleId, Severity Severity, string Message);

public sealed record CommentDto(
    string Path, int Line, string RuleId, Severity Severity, string Body, string? Suggestion, string? DocsUrl);

/// <summary>One review with everything in it.</summary>
public sealed record ReviewDetail(
    long Id, string Owner, string Repo, int PullRequestNumber, string PullRequestUrl, string HeadSha,
    string Model, string PromptVersion, DateTimeOffset CreatedAt, string Summary,
    long InputTokens, long OutputTokens, long DurationMs, FixProgress? Fixes,
    IReadOnlyList<FindingDto> Findings, IReadOnlyList<CommentDto> Comments)
{
    public static ReviewDetail From(StoredReview r) => new(
        r.Id, r.Owner, r.Repo, r.PullRequestNumber,
        $"https://github.com/{r.Owner}/{r.Repo}/pull/{r.PullRequestNumber}",
        r.HeadSha, r.Model, r.PromptVersion, r.CreatedAt, r.Summary,
        r.InputTokens, r.OutputTokens, r.DurationMs, ReviewSummary.FixesOf(r),
        [.. r.Findings.Select(f => new FindingDto(
            f.Path, f.Line, f.RuleId, RuleSeverity.For(f.RuleId), f.Message))],
        [.. r.Comments.Select(c => new CommentDto(
            c.Path, c.Line, c.RuleId, RuleSeverity.For(c.RuleId), c.Body, c.Suggestion, RuleDocs.UrlFor(c.RuleId)))]);
}
