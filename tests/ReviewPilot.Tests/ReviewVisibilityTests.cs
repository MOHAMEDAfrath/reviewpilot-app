using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

/// <summary>The rule by itself, on a list in memory: no database needed.</summary>
public class ReviewVisibilityTests
{
    private static readonly IQueryable<StoredReview> Reviews = new[]
    {
        ReviewApiTests.Row("demo", 1, DateTimeOffset.UnixEpoch),
        ReviewApiTests.Row("alice", 2, DateTimeOffset.UnixEpoch),
        ReviewApiTests.Row("bob", 3, DateTimeOffset.UnixEpoch),
    }.AsQueryable();

    [Fact]
    public void A_signed_in_person_sees_only_their_own_reviews()
    {
        var alice = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "Cookies"));

        Assert.Equal(["alice"], Reviews.VisibleTo(alice, "demo").Select(r => r.Owner));
    }

    [Fact]
    public void A_visitor_who_is_not_signed_in_sees_the_demo()
    {
        var visitor = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.Equal(["demo"], Reviews.VisibleTo(visitor, "demo").Select(r => r.Owner));
    }
}

/// <summary>Both endpoints must use the rule.</summary>
[Collection(TestDatabase.Collection)]
public class ReviewPrivacyTests
{
    [PostgresFact]
    public async Task List_and_detail_show_only_your_own_reviews()
    {
        using var client = await ReviewApiTests.ClientWithReviews(
            ReviewApiTests.Row(ApiFactory.DemoOwner, 1, DateTimeOffset.UnixEpoch),
            ReviewApiTests.Row("alice", 2, DateTimeOffset.UnixEpoch));
        var demoReview = (await client.GetFromJsonAsync<ReviewPage>("/api/reviews"))!;
        Assert.Equal([ApiFactory.DemoOwner], demoReview.Items.Select(i => i.Owner));

        client.DefaultRequestHeaders.Add(ReviewApiTests.TestUserHeader, "alice");

        var list = (await client.GetFromJsonAsync<ReviewPage>("/api/reviews"))!;
        Assert.Equal(["alice"], list.Items.Select(i => i.Owner));
        Assert.Equal(1, list.TotalCount); // the count must not give away other people's reviews
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/reviews/{list.Items[0].Id}")).StatusCode);
        // Guessing the number of someone else's review: 404, as if it did not exist.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/reviews/{demoReview.Items[0].Id}")).StatusCode);
    }
}
