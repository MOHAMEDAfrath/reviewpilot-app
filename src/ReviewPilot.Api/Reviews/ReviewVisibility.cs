using System.Security.Claims;
using ReviewPilot.Api.Data;

namespace ReviewPilot.Api.Reviews;

/// <summary>Who may see which reviews. In one place, so the list and the detail page can't disagree.</summary>
public static class ReviewVisibility
{
    /// <summary>
    /// Signed in: only reviews of your own repos. Not signed in: the demo owner's reviews.
    /// </summary>
    public static IQueryable<StoredReview> VisibleTo(
        this IQueryable<StoredReview> reviews, ClaimsPrincipal user, string demoOwner)
    {
        var owner = user.Identity?.Name ?? demoOwner;

        return reviews.Where(r => r.Owner == owner);
    }
}
