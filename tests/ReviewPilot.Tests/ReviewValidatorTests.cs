using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class ReviewValidatorTests
{
    private static readonly Finding Rethrow = new("src/Order.cs", 12, "CA2200", "Re-throwing changes stack information");
    private static readonly Finding EmptyCatch = new("src/Cart.cs", 30, "RP0001", "This catch block is empty");

    private static ReviewComment Comment(
        string path = "src/Order.cs", int line = 12, string ruleId = "CA2200", string body = "Use throw; instead.") =>
        new(path, line, ruleId, body, Suggestion: "throw;");

    private static ReviewResult Result(params ReviewComment[] comments) => new("A summary", comments);

    [Fact]
    public void Keeps_a_comment_that_matches_a_finding()
    {
        var kept = ReviewValidator.Keep(Result(Comment()), [Rethrow]);

        Assert.Equal([Comment()], kept.Comments);
    }

    [Fact]
    public void Keeps_the_summary()
    {
        var kept = ReviewValidator.Keep(Result(), [Rethrow]);

        Assert.Equal("A summary", kept.Summary);
    }

    [Theory]
    [InlineData("src/Other.cs", 12, "CA2200")] // wrong file
    [InlineData("src/Order.cs", 13, "CA2200")] // wrong line
    [InlineData("src/Order.cs", 12, "CA1806")] // wrong rule
    public void Drops_a_comment_that_does_not_match_any_finding(string path, int line, string ruleId)
    {
        // The model invented this, or a diff tricked it into commenting here.
        var kept = ReviewValidator.Keep(Result(Comment(path, line, ruleId)), [Rethrow]);

        Assert.Empty(kept.Comments);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Drops_a_comment_with_an_empty_body(string body)
    {
        var kept = ReviewValidator.Keep(Result(Comment(body: body)), [Rethrow]);

        Assert.Empty(kept.Comments);
    }

    [Fact]
    public void Keeps_only_the_first_comment_for_the_same_finding()
    {
        var first = Comment(body: "First explanation.");
        var second = Comment(body: "Second explanation.");

        var kept = ReviewValidator.Keep(Result(first, second), [Rethrow]);

        Assert.Equal([first], kept.Comments);
    }

    [Fact]
    public void Keeps_comments_for_different_findings()
    {
        var onRethrow = Comment();
        var onEmptyCatch = Comment("src/Cart.cs", 30, "RP0001", "Log or rethrow the exception.");

        var kept = ReviewValidator.Keep(Result(onRethrow, onEmptyCatch), [Rethrow, EmptyCatch]);

        Assert.Equal([onRethrow, onEmptyCatch], kept.Comments);
    }

    [Fact]
    public void No_findings_means_no_comments()
    {
        var kept = ReviewValidator.Keep(Result(Comment()), []);

        Assert.Empty(kept.Comments);
    }
}
