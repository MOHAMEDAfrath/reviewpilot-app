using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

/// <summary>Mapping and paging rules: no database needed.</summary>
public class ReviewDtoTests
{
    [Fact]
    public void Summary_counts_findings_and_comments()
    {
        var summary = ReviewSummary.From(ReviewApiTests.Row("octo", 7, DateTimeOffset.UnixEpoch));

        Assert.Equal(("octo", "shop", 7), (summary.Owner, summary.Repo, summary.PullRequestNumber));
        Assert.Equal((2, 1), (summary.FindingCount, summary.CommentCount));
    }

    [Fact]
    public void Detail_links_to_the_pull_request_and_keeps_the_comments()
    {
        var detail = ReviewDetail.From(ReviewApiTests.Row("octo", 7, DateTimeOffset.UnixEpoch));

        Assert.Equal("https://github.com/octo/shop/pull/7", detail.PullRequestUrl);
        Assert.Equal(new CommentDto("src/Order.cs", 16, "CA2200", Severity.Medium, "Use throw;.", "            throw;",
            "https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2200"), Assert.Single(detail.Comments));
        Assert.Equal(2, detail.Findings.Count);
    }

    [Fact]
    public void What_is_fixed_is_sent_only_when_it_is_known()
    {
        var row = ReviewApiTests.Row("octo", 7, DateTimeOffset.UnixEpoch);
        Assert.Null(ReviewSummary.From(row).Fixes);
        Assert.Null(ReviewDetail.From(row).Fixes);

        (row.FixedCount, row.ReportedCount) = (0, 2); // 0 is known, too
        Assert.Equal(new FixProgress(0, 2), ReviewSummary.From(row).Fixes);
        Assert.Contains("\"fixes\":{\"fixed\":0,\"reported\":2}",
            JsonSerializer.Serialize(ReviewDetail.From(row), JsonSerializerOptions.Web));
    }

    [Theory]
    [InlineData(1, 20, true)]
    [InlineData(1, 100, true)]
    [InlineData(0, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    public void Paging_must_be_in_range(int page, int pageSize, bool valid)
    {
        Assert.Equal(valid, ReviewEndpoints.PagingErrors(page, pageSize) is null);
    }
}

/// <summary>The endpoints through the real HTTP pipeline.</summary>
[Collection(TestDatabase.Collection)]
public class ReviewApiTests
{
    [Fact]
    public async Task Bad_paging_returns_400_before_touching_the_database()
    {
        using var factory = new ApiFactory(); // its connection string points nowhere

        var response = await factory.CreateClient().GetAsync("/api/reviews?pageSize=500");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task No_other_site_may_read_the_api()
    {
        using var factory = new ApiFactory();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/reviews?pageSize=500");
        request.Headers.Add("Origin", "https://evil.example");

        var response = await factory.CreateClient().SendAsync(request);

        // Without this header, the browser hides the answer from the other site's code.
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void Severity_is_sent_as_text()
    {
        var json = JsonSerializer.Serialize(ReviewDetail.From(Row("octo", 7, Day(1))), JsonSerializerOptions.Web);

        Assert.Contains("\"severity\":\"Medium\"", json); // CA2200
        Assert.Contains("\"severity\":\"High\"", json);   // RP0001
    }

    [PostgresFact]
    public async Task List_is_newest_first_and_paged()
    {
        using var client = await ClientWithReviews(
            Row("octo", 1, Day(1)), Row("octo", 3, Day(3)), Row("octo", 2, Day(2)));

        var page1 = await client.GetFromJsonAsync<ReviewPage>("/api/reviews?pageSize=2");
        var page2 = await client.GetFromJsonAsync<ReviewPage>("/api/reviews?pageSize=2&page=2");

        Assert.Equal([3, 2], page1!.Items.Select(i => i.PullRequestNumber));
        Assert.Equal([1], page2!.Items.Select(i => i.PullRequestNumber));
        Assert.Equal(3, page1.TotalCount);
    }

    [PostgresFact]
    public async Task Totals_count_every_page_but_only_your_reviews()
    {
        var clean = Row("octo", 2, Day(2));
        clean.Findings.Clear();
        using var client = await ClientWithReviews(
            Row("octo", 1, Day(1)), clean, Row("octo", 3, Day(3)), Row("other", 4, Day(4))); // 2 findings each

        var page = await client.GetFromJsonAsync<ReviewPage>("/api/reviews?pageSize=1");
        var afterTheEnd = await client.GetFromJsonAsync<ReviewPage>("/api/reviews?page=9");

        Assert.Equal((3, 2, 4), (page!.TotalCount, page.TotalWithFindings, page.TotalFindings));
        Assert.Equal((3, 2, 4), (afterTheEnd!.TotalCount, afterTheEnd.TotalWithFindings, afterTheEnd.TotalFindings));
    }

    [PostgresFact]
    public async Task Totals_are_zero_without_reviews()
    {
        using var client = await ClientWithReviews();

        var page = await client.GetFromJsonAsync<ReviewPage>("/api/reviews");

        Assert.Equal((0, 0, 0), (page!.TotalCount, page.TotalWithFindings, page.TotalFindings));
    }

    [PostgresFact]
    public async Task Detail_returns_the_review_with_its_findings_and_comments()
    {
        using var client = await ClientWithReviews(Row("octo", 7, Day(1)));
        var id = (await client.GetFromJsonAsync<ReviewPage>("/api/reviews"))!.Items.Single().Id;

        var detail = await client.GetFromJsonAsync<ReviewDetail>($"/api/reviews/{id}");

        Assert.Equal(("octo", 7, "A summary."), (detail!.Owner, detail.PullRequestNumber, detail.Summary));
        Assert.Equal(2, detail.Findings.Count);
        Assert.Equal("            throw;", Assert.Single(detail.Comments).Suggestion);
    }

    [PostgresFact]
    public async Task Detail_of_an_unknown_review_is_404()
    {
        using var client = await ClientWithReviews();

        var response = await client.GetAsync("/api/reviews/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- helpers ----

    private static DateTimeOffset Day(int day) => new(2026, 12, day, 9, 0, 0, TimeSpan.Zero);

    internal static StoredReview Row(string owner, int number, DateTimeOffset createdAt) => new()
    {
        Owner = owner,
        Repo = "shop",
        PullRequestNumber = number,
        HeadSha = new string('a', 40),
        Model = "gemini-test",
        PromptVersion = "3c54ba4b",
        Summary = "A summary.",
        InputTokens = 700,
        OutputTokens = 150,
        DurationMs = 2345,
        CreatedAt = createdAt,
        Findings =
        [
            new() { Path = "src/Order.cs", Line = 16, RuleId = "CA2200", Message = "Re-throwing changes stack information" },
            new() { Path = "src/Order.cs", Line = 30, RuleId = "RP0001", Message = "Empty catch block" },
        ],
        Comments = [new() { Path = "src/Order.cs", Line = 16, RuleId = "CA2200", Body = "Use throw;.", Suggestion = "            throw;" }],
    };

    /// <summary>A fresh test database with these rows, and an API client that reads from it.</summary>
    internal static async Task<HttpClient> ClientWithReviews(params StoredReview[] rows)
    {
        var dbFactory = await TestDatabase.CreateAsync();
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            db.AddRange(rows);
            await db.SaveChangesAsync();
        }

        var factory = new ApiFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(dbFactory);
                services.AddSingleton<IStartupFilter, TestUser>();
            }));
        return factory.CreateClient();
    }

    internal const string TestUserHeader = "X-Test-User";

    /// <summary>Signs a request in as the name in the test header. Exists only in the tests.</summary>
    private sealed class TestUser : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextStep) =>
            {
                if (context.Request.Headers[TestUserHeader].ToString() is { Length: > 0 } name)
                    context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "Test"));
                return nextStep(context);
            });
            next(app);
        };
    }
}
