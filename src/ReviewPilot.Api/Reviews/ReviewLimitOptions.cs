using System.ComponentModel.DataAnnotations;

namespace ReviewPilot.Api.Reviews;

/// <summary>
/// Bound from the "ReviewLimits" configuration section. Everyone who installs the app
/// shares one Gemini quota, so each day (UTC) has a limit.
/// </summary>
public sealed class ReviewLimitOptions
{
    /// <summary>Reviews per GitHub account. An installation belongs to one account.</summary>
    [Range(0, int.MaxValue)]
    public int PerOwnerPerDay { get; init; } = 10;

    /// <summary>Reviews for all accounts together.</summary>
    [Range(0, int.MaxValue)]
    public int TotalPerDay { get; init; } = 50;

    public bool IsReached(ReviewCounts today) =>
        today.ForOwner >= PerOwnerPerDay || today.Total >= TotalPerDay;
}

/// <summary>How many reviews were stored today: for one owner, and for everyone.</summary>
public readonly record struct ReviewCounts(int ForOwner, int Total);
