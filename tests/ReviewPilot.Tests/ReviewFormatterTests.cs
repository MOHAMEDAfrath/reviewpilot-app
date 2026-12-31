using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class ReviewFormatterTests
{
    private static ReviewComment Comment(string? suggestion) =>
        new("src/Order.cs", 18, "CA2200", "throw ex; resets the stack trace.", suggestion);

    [Fact]
    public void Comment_with_a_suggestion_gets_a_suggestion_block_and_footer()
    {
        var body = ReviewFormatter.CommentBody(Comment("throw;"));

        Assert.Equal(
            "throw ex; resets the stack trace.\n" +
            "\n" +
            "```suggestion\n" +
            "throw;\n" +
            "```\n" +
            "\n" +
            "<sub>Medium · CA2200 · [Learn more](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2200) · ReviewPilot</sub>",
            body);
    }

    [Fact]
    public void Suggestion_keeps_its_indentation()
    {
        // GitHub replaces the whole line, so trimming would break the indentation.
        var body = ReviewFormatter.CommentBody(Comment("            throw;"));

        Assert.Contains("```suggestion\n            throw;\n```", body);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Comment_without_a_suggestion_has_no_suggestion_block(string? suggestion)
    {
        var body = ReviewFormatter.CommentBody(Comment(suggestion));

        Assert.Equal("throw ex; resets the stack trace.\n\n<sub>Medium · CA2200 · [Learn more](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2200) · ReviewPilot</sub>", body);
    }

    [Fact]
    public void Suggestion_containing_a_code_fence_is_left_out()
    {
        // ``` inside the block would end it early and break the comment's Markdown.
        var body = ReviewFormatter.CommentBody(Comment("var s = \"```\";"));

        Assert.DoesNotContain("```suggestion", body);
        Assert.StartsWith("throw ex; resets the stack trace.", body);
    }

    [Theory]
    [InlineData(0, "ReviewPilot found no issues on the changed lines.")]
    [InlineData(1, "ReviewPilot found 1 issue on the changed lines.")]
    [InlineData(3, "ReviewPilot found 3 issues on the changed lines.")]
    public void Review_body_is_the_summary_then_the_issue_count(int count, string countLine)
    {
        var review = new ReviewResult(
            "Adds order saving.", Enumerable.Repeat(Comment("throw;"), count).ToList());

        Assert.Equal("Adds order saving.\n\n" + countLine, ReviewFormatter.ReviewBody(review, isFollowUp: false));
    }

    [Theory]
    [InlineData(0, "ReviewPilot found no new issues since the last review.")]
    [InlineData(1, "ReviewPilot found 1 new issue since the last review.")]
    [InlineData(3, "ReviewPilot found 3 new issues since the last review.")]
    public void After_a_push_the_body_counts_only_new_issues(int count, string countLine)
    {
        var review = new ReviewResult(
            "Adds order saving.", Enumerable.Repeat(Comment("throw;"), count).ToList());

        Assert.Equal("Adds order saving.\n\n" + countLine, ReviewFormatter.ReviewBody(review, isFollowUp: true));
    }

    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(0, 1, null)]
    [InlineData(0, 4, null)]
    [InlineData(1, 1, "The reported issue is fixed.")]
    [InlineData(1, 4, "1 of 4 reported issues is fixed.")]
    [InlineData(2, 4, "2 of 4 reported issues are fixed.")]
    [InlineData(2, 2, "All 2 reported issues are fixed.")]
    [InlineData(4, 4, "All 4 reported issues are fixed.")]
    public void Says_how_many_reported_issues_are_fixed(int isFixed, int reported, string? expected)
    {
        Assert.Equal(expected, ReviewFormatter.FixedSentence(new FixProgress(isFixed, reported)));
    }

    [Fact]
    public void A_review_after_a_push_ends_with_what_is_fixed()
    {
        var review = new ReviewResult("Adds order saving.", [Comment("throw;")]);
        const string withoutFixes = "Adds order saving.\n\nReviewPilot found 1 new issue since the last review.";

        Assert.Equal(
            withoutFixes + "\n\n2 of 4 reported issues are fixed.\n\n<!-- reviewpilot:fixed 2/4 -->",
            ReviewFormatter.ReviewBody(review, isFollowUp: true, new FixProgress(2, 4)));
        Assert.Equal(withoutFixes, ReviewFormatter.ReviewBody(review, isFollowUp: true, new FixProgress(0, 4)));
    }

    [Fact]
    public void Limit_message_says_what_happened_and_when_reviews_start_again()
    {
        Assert.Equal(
            "ReviewPilot has reached its daily limit, so this commit wasn't reviewed.\n\n" +
            "Pushes after 00:00 UTC are reviewed again, including the changes in this one.\n\n" +
            "<!-- reviewpilot:daily-limit -->",
            ReviewFormatter.LimitBody());
    }
}
