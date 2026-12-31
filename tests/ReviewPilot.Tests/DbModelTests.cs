using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ReviewPilot.Api.Data;

namespace ReviewPilot.Tests;

/// <summary>
/// Checks the EF Core model (what the migration will create) without a database:
/// building the model only needs the provider, not a connection.
/// </summary>
public class DbModelTests
{
    private static readonly IEntityType Review = BuildModel().FindEntityType(typeof(StoredReview))
        ?? throw new InvalidOperationException("StoredReview is not in the model: add a DbSet<StoredReview> Reviews.");

    private static IModel BuildModel()
    {
        var options = new DbContextOptionsBuilder<ReviewPilotDb>();
        ReviewPilotDb.Configure(options, "Host=unused"); // never connects
        using var db = new ReviewPilotDb(options.Options);
        return db.GetService<IDesignTimeModel>().Model; // the full model, as migrations see it
    }

    private static IProperty Property(string name) =>
        Review.FindProperty(name) ?? throw new InvalidOperationException($"StoredReview has no {name} property.");

    [Fact]
    public void Reviews_go_in_a_snake_case_table()
    {
        Assert.Equal("reviews", Review.GetTableName());
        Assert.Equal("pull_request_number", Property("PullRequestNumber").GetColumnName());
    }

    [Fact]
    public void Id_is_the_key()
    {
        Assert.Equal(["Id"], Review.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    [Theory]
    [InlineData("Owner", 100)]
    [InlineData("Repo", 100)]
    [InlineData("HeadSha", 40)]
    [InlineData("Model", 100)]
    [InlineData("PromptVersion", 8)]
    public void Short_text_is_required_and_limited(string name, int maxLength)
    {
        Assert.False(Property(name).IsNullable);
        Assert.Equal(maxLength, Property(name).GetMaxLength());
    }

    [Theory]
    [InlineData("PullRequestNumber")]
    [InlineData("Summary")]
    [InlineData("InputTokens")]
    [InlineData("OutputTokens")]
    [InlineData("DurationMs")]
    public void Review_details_are_required(string name)
    {
        Assert.False(Property(name).IsNullable);
    }

    [Fact]
    public void CreatedAt_is_a_utc_timestamp()
    {
        Assert.Equal(typeof(DateTimeOffset), Property("CreatedAt").ClrType);
        Assert.Equal("timestamp with time zone", Property("CreatedAt").GetColumnType());
    }

    [Fact]
    public void Reviews_of_one_pull_request_are_found_by_an_index()
    {
        Assert.Contains(Review.GetIndexes(), index =>
            index.Properties.Select(p => p.Name).SequenceEqual(["Owner", "Repo", "PullRequestNumber"]));
    }

    [Theory]
    [InlineData("Findings", "findings")]
    [InlineData("Comments", "comments")]
    public void Lists_are_stored_as_jsonb_in_the_review_row(string navigation, string column)
    {
        var target = Review.FindNavigation(navigation)?.TargetEntityType
            ?? throw new InvalidOperationException($"StoredReview has no owned {navigation} list.");

        Assert.True(target.IsMappedToJson());
        Assert.Equal(column, target.GetContainerColumnName());
        // The store type is decided by Npgsql when it maps the table, so ask the table.
        var table = Review.Model.GetRelationalModel().FindTable("reviews", null)!;
        Assert.Equal("jsonb", table.FindColumn(column)!.StoreType);
    }

    [Fact]
    public void A_comment_keeps_its_optional_suggestion()
    {
        var comment = Review.FindNavigation("Comments")!.TargetEntityType;

        Assert.True(comment.FindProperty("Suggestion")!.IsNullable);
        Assert.False(comment.FindProperty("Body")!.IsNullable);
    }
}
