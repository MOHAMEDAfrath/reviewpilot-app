namespace ReviewPilot.Api.Reviews;

/// <summary>
/// One Gemini review plus what it cost. Kept apart from <see cref="ReviewResult"/>,
/// because that record is the JSON schema Gemini fills in.
/// </summary>
public sealed record ReviewRun(
    ReviewResult Result, string Model, long InputTokens, long OutputTokens, TimeSpan Duration);
