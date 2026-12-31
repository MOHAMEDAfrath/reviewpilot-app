using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Api.Reviews;

/// <summary>
/// Grounding: the model may only explain findings Roslyn really produced,
/// so anything it invents is thrown away before it reaches GitHub.
/// </summary>
public static class ReviewValidator
{
    /// <summary>
    /// Keeps the comments that match a finding (same Path, Line and RuleId) and have a
    /// non-empty body, at most one per finding. The summary is kept as it is.
    /// </summary>
    public static ReviewResult Keep(ReviewResult result, IReadOnlyList<Finding> findings)
    {
        var unmatched = findings.Select(x => (x.Path, x.Line, x.RuleId)).ToHashSet();
        var kept = new List<ReviewComment>();
        foreach (var comment in result.Comments)
        {
            if (string.IsNullOrWhiteSpace(comment.Body)) continue;
            if (unmatched.Remove((comment.Path, comment.Line, comment.RuleId)))
            {
                kept.Add(comment);
            }
        }

        return result with { Comments = kept };
    }
}
