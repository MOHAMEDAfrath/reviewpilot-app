using System.ComponentModel;

namespace ReviewPilot.Api.Reviews;

// The [Description] texts go into the JSON schema that Gemini receives,
// so they are instructions to the model as well as documentation.

/// <summary>What Gemini returns for one pull request.</summary>
public sealed record ReviewResult(
    [property: Description("Two or three sentences: what the change does and how risky it is.")]
    string Summary,
    [property: Description("One comment per finding you were given. Empty if there were no findings.")]
    IReadOnlyList<ReviewComment> Comments);

/// <summary>A review comment on one line, explaining one Roslyn finding.</summary>
public sealed record ReviewComment(
    [property: Description("The file path, copied exactly from the finding.")]
    string Path,
    [property: Description("The line number, copied exactly from the finding.")]
    int Line,
    [property: Description("The rule id, copied exactly from the finding, for example CA2200.")]
    string RuleId,
    [property: Description("Plain-English explanation: what is wrong and what could go wrong at runtime.")]
    string Body,
    [property: Description("The complete line, rewritten so that the problem is gone.")]
    string? Suggestion);
