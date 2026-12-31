using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

[Collection(TestDatabase.Collection)]
public class ReviewStoreTests
{
    private static readonly PullRequestJob Job = new(1, "octo", "shop", 7, "opened", "0123456789abcdef0123456789abcdef01234567");
    private static readonly Finding Rethrow = new("src/Order.cs", 16, "CA2200", "Re-throwing changes stack information");
    private static readonly ReviewRun Run = new(
        new ReviewResult("A summary.", [new ReviewComment("src/Order.cs", 16, "CA2200", "Use throw;.", null)]),
        "gemini-test", 700, 150, TimeSpan.FromMilliseconds(2345));
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Maps_a_review_run_to_a_row()
    {
        var row = ReviewStore.ToStoredReview(Job, [Rethrow], Run, "3c54ba4b", Now);

        Assert.Equal(("octo", "shop", 7, Job.HeadSha), (row.Owner, row.Repo, row.PullRequestNumber, row.HeadSha));
        Assert.Equal(("gemini-test", "3c54ba4b", "A summary."), (row.Model, row.PromptVersion, row.Summary));
        Assert.Equal((700L, 150L, 2345L, Now), (row.InputTokens, row.OutputTokens, row.DurationMs, row.CreatedAt));
        var finding = Assert.Single(row.Findings);
        Assert.Equal(("CA2200", 16, Rethrow.Message), (finding.RuleId, finding.Line, finding.Message));
        var comment = Assert.Single(row.Comments);
        Assert.Equal(("Use throw;.", null), (comment.Body, comment.Suggestion));
    }

    [PostgresFact]
    public async Task Saves_a_review_and_reads_it_back_from_postgres()
    {
        var dbFactory = await TestDatabase.CreateAsync();
        var store = new ReviewStore(dbFactory, new FixedTime(Now));

        await store.SaveAsync(Job, [Rethrow], Run);

        await using var db = await dbFactory.CreateDbContextAsync();
        var row = await db.Set<StoredReview>().SingleAsync();
        Assert.Equal(("octo", 7, Now), (row.Owner, row.PullRequestNumber, row.CreatedAt));
        Assert.Equal("CA2200", Assert.Single(row.Findings).RuleId);   // read back from jsonb
        Assert.Null(Assert.Single(row.Comments).Suggestion);
    }

    [PostgresFact]
    public async Task Counts_todays_reviews_for_the_owner_and_in_total()
    {
        var dbFactory = await TestDatabase.CreateAsync();
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            var midnight = new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero); // Now is 10:00 that day
            db.AddRange(
                Row("octo", midnight),                 // today starts exactly at midnight
                Row("octo", midnight.AddHours(9)),
                Row("octo", midnight.AddSeconds(-1)),  // yesterday
                Row("other", midnight.AddHours(1)));   // someone else, only in the total
            await db.SaveChangesAsync();
        }

        var counts = await new ReviewStore(dbFactory, new FixedTime(Now)).CountTodayAsync("octo");

        Assert.Equal(new ReviewCounts(ForOwner: 2, Total: 3), counts);

        static StoredReview Row(string owner, DateTimeOffset createdAt) =>
            new() { Owner = owner, Repo = "shop", PullRequestNumber = 1, CreatedAt = createdAt };
    }

    [PostgresFact]
    public async Task Finds_the_commit_of_the_newest_review()
    {
        var dbFactory = await TestDatabase.CreateAsync();
        // Not saved in order of time, so the query has to sort.
        await SaveAsync(Job with { HeadSha = "first" }, Now);
        await SaveAsync(Job with { HeadSha = "third" }, Now.AddHours(2));
        await SaveAsync(Job with { HeadSha = "second" }, Now.AddHours(1));
        // Newer, but not this pull request.
        await SaveAsync(Job with { HeadSha = "other number", Number = 8 }, Now.AddHours(3));
        await SaveAsync(Job with { HeadSha = "other repo", Repo = "blog" }, Now.AddHours(3));
        await SaveAsync(Job with { HeadSha = "other owner", Owner = "other" }, Now.AddHours(3));

        var sha = await new ReviewStore(dbFactory, new FixedTime(Now)).LastReviewedShaAsync("octo", "shop", 7);

        Assert.Equal("third", sha);

        Task SaveAsync(PullRequestJob job, DateTimeOffset at) =>
            new ReviewStore(dbFactory, new FixedTime(at)).SaveAsync(job, [Rethrow], Run);
    }

    [PostgresFact]
    public async Task Lists_the_reported_rules_of_all_reviews_of_a_pull_request()
    {
        var store = new ReviewStore(await TestDatabase.CreateAsync(), new FixedTime(Now));
        Finding Of(string rule) => Rethrow with { RuleId = rule };
        await store.SaveAsync(Job, [Of("CA2200"), Of("RP0006")], Run);
        await store.SaveAsync(Job, [], Run);
        await store.SaveAsync(Job, [Of("CA2200")], Run);
        await store.SaveAsync(Job with { Number = 8 }, [Of("RP0001")], Run); // another pull request
        await store.SaveAsync(Job with { Owner = "other" }, [Of("RP0002")], Run);

        Assert.Equal(["CA2200", "CA2200", "RP0006"], (await store.ReportedRulesAsync("octo", "shop", 7)).Order());
        Assert.Empty(await store.ReportedRulesAsync("octo", "shop", 9));
    }

    [PostgresFact]
    public async Task Stores_what_is_fixed_on_every_review_of_the_pull_request()
    {
        var dbFactory = await TestDatabase.CreateAsync();
        var store = new ReviewStore(dbFactory, new FixedTime(Now));
        await store.SaveAsync(Job, [Rethrow], Run);
        await store.SaveAsync(Job, [Rethrow], Run);
        await store.SaveAsync(Job with { Number = 8 }, [Rethrow], Run); // not this pull request
        await store.SaveAsync(Job with { Repo = "blog" }, [Rethrow], Run);
        await store.SaveAsync(Job with { Owner = "other" }, [Rethrow], Run);

        await store.SaveProgressAsync(Job, new FixProgress(1, 2));
        Assert.Equal([(1, 2), (1, 2), (null, null), (null, null), (null, null)], await NumbersAsync());

        await store.SaveProgressAsync(Job, null); // unknown: the old numbers go away
        Assert.All(await NumbersAsync(), numbers => Assert.Equal((null, null), numbers));

        async Task<(int?, int?)[]> NumbersAsync()
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            return [.. (await db.Reviews.OrderBy(r => r.Id).ToListAsync()).Select(r => (r.FixedCount, r.ReportedCount))];
        }
    }

    [PostgresFact]
    public async Task A_pull_request_without_a_review_has_no_last_commit()
    {
        var dbFactory = await TestDatabase.CreateAsync();

        Assert.Null(await new ReviewStore(dbFactory, new FixedTime(Now)).LastReviewedShaAsync("octo", "shop", 7));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>
/// A test that needs a real PostgreSQL. It is skipped, not failed, when no connection
/// string is configured, so `dotnet test` still passes on a machine without Postgres.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (TestDatabase.ConnectionString is null)
            Skip = "No ConnectionStrings:ReviewPilot in user-secrets or environment variables.";
    }
}

/// <summary>
/// A separate "_test" database next to the app's one, rebuilt from the migrations for each
/// test, so tests never touch real reviews and the migrations themselves get tested.
/// </summary>
public static class TestDatabase
{
    /// <summary>
    /// Tests that use the test database share this xUnit collection, so they run one at a
    /// time instead of deleting the database under each other.
    /// </summary>
    public const string Collection = "Postgres";

    public static string? ConnectionString { get; } = Build();

    private static string? Build()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets(typeof(ReviewStore).Assembly, optional: true)   // the API's secrets
            .AddEnvironmentVariables()                                       // CI
            .Build();
        if (config.GetConnectionString("ReviewPilot") is not { Length: > 0 } app)
            return null;

        var builder = new NpgsqlConnectionStringBuilder(app);
        builder.Database += "_test";
        return builder.ConnectionString;
    }

    public static async Task<IDbContextFactory<ReviewPilotDb>> CreateAsync()
    {
        var options = new DbContextOptionsBuilder<ReviewPilotDb>();
        ReviewPilotDb.Configure(options, ConnectionString!);
        var factory = new Factory(options.Options);

        await using var db = factory.CreateDbContext();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        return factory;
    }

    private sealed class Factory(DbContextOptions<ReviewPilotDb> options) : IDbContextFactory<ReviewPilotDb>
    {
        public ReviewPilotDb CreateDbContext() => new(options);
    }
}
