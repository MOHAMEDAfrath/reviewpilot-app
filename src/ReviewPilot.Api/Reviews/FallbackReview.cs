using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Api.Reviews;

/// <summary>The reviews we post without Gemini: when it can't be used, and when there is nothing to explain.</summary>
public static class FallbackReview
{
    /// <summary>Stored where a Gemini review has the model name, so the dashboard shows the difference.</summary>
    public const string Model = "Roslyn only";

    public const string Summary =
        "The AI explanation isn't available right now, so these are the analyzer's own messages.";

    /// <summary>
    /// For a pull request without findings. It says what was checked, and not that nothing was found:
    /// <see cref="ReviewFormatter.ReviewBody"/> adds that line.
    /// </summary>
    public static readonly ReviewResult NothingFound =
        new("ReviewPilot checks C# code for known mistake patterns. It doesn't look for logic bugs.", []);

    /// <summary>One comment per finding, in the same order, without a suggested fix.</summary>
    public static ReviewResult From(IReadOnlyList<Finding> findings)
    {
        return new ReviewResult(Summary, findings
            .Select(x => new ReviewComment(x.Path, x.Line, x.RuleId, GeminiRetry.DefuseMentions(x.Message), null))
            .ToList());
    }
}
