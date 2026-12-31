using System.ComponentModel.DataAnnotations;

namespace ReviewPilot.Api.Reviews;

/// <summary>Bound from the "Gemini" configuration section.</summary>
public sealed class GeminiOptions
{
    [Required]
    public string Model { get; init; } = "";

    [Required]
    public string Endpoint { get; init; } = "";

    [Required]
    public string ApiKey { get; init; } = "";

    /// <summary>Roughly 15,000 tokens, at about 4 characters each.</summary>
    [Range(1, int.MaxValue)]
    public int MaxDiffChars { get; init; } = 60_000;

    /// <summary>Wait before the first retry; it grows for each one after that.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);
}
