using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Api.Reviews;

/// <summary>The review we post when Gemini can't be used: Roslyn's findings in Roslyn's own words.</summary>
public static class FallbackReview
{
    /// <summary>Stored where a Gemini review has the model name, so the dashboard shows the difference.</summary>
    public const string Model = "Roslyn only";

    public const string Summary =
        "The AI explanation isn't available right now, so these are the analyzer's own messages.";

    /// <summary>One comment per finding, in the same order, without a suggested fix.</summary>
    public static ReviewResult From(IReadOnlyList<Finding> findings)
    {
        return new ReviewResult(Summary, findings
            .Select(x => new ReviewComment(x.Path, x.Line, x.RuleId, GeminiRetry.DefuseMentions(x.Message), null))
            .ToList());
    }
}
