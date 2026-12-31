using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;
using ReviewPilot.Eval;

namespace ReviewPilot.Tests;

public class EvalScorerTests
{
    private static readonly Finding Rethrow = new("src/ca2200-rethrow/Input.cs", 16, "CA2200", "Re-throwing caught exception changes stack information");

    private static ReviewComment Comment(string body = "Use throw; to keep the stack trace.", string? suggestion = null, int line = 16) =>
        new("src/ca2200-rethrow/Input.cs", line, "CA2200", body, suggestion);

    private static ReviewResult Review(params ReviewComment[] comments) => new("A summary.", comments);

    // ---- Found ----

    [Fact]
    public void Found_passes_when_every_expected_finding_is_there()
    {
        var result = EvalScorer.Found([new ExpectedFinding("CA2200", 16)], [Rethrow]);

        Assert.Equal((1, 1), (result.Passed, result.Total));
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void Found_reports_missing_and_extra_findings()
    {
        var result = EvalScorer.Found([new ExpectedFinding("CA2200", 15)], [Rethrow]);

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Equal(["missing CA2200 on line 15", "extra CA2200 on line 16"], result.Problems);
    }

    // ---- Covered ----

    [Fact]
    public void Covered_counts_findings_that_have_a_comment()
    {
        var result = EvalScorer.Covered([Rethrow], Review(Comment()));

        Assert.Equal((1, 1), (result.Passed, result.Total));
    }

    [Fact]
    public void Covered_reports_a_finding_without_a_comment()
    {
        var result = EvalScorer.Covered([Rethrow], Review());

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Equal(["no comment for CA2200 on line 16"], result.Problems);
    }

    // ---- Fixes: Roslyn grades Gemini's suggestion ----

    private static readonly RoslynReviewer Roslyn = RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);
    private static readonly EvalCase RethrowCase = EvalCase.LoadAll().Single(c => c.Name == "ca2200-rethrow");

    [Fact]
    public async Task Fixes_passes_when_the_suggestion_removes_the_finding()
    {
        var result = await EvalScorer.FixesAsync(
            RethrowCase.ToSourceFile(), Review(Comment(suggestion: "            throw;")), Roslyn);

        Assert.Equal((1, 1), (result.Passed, result.Total));
    }

    [Fact]
    public async Task Fixes_fails_when_the_finding_is_still_there()
    {
        var result = await EvalScorer.FixesAsync(
            RethrowCase.ToSourceFile(), Review(Comment(suggestion: "            throw ex; // fixed")), Roslyn);

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Equal(["suggestion for CA2200 on line 16 doesn't fix it"], result.Problems);
    }

    [Fact]
    public async Task Fixes_fails_when_the_suggestion_breaks_the_syntax()
    {
        // No semicolon: the finding disappears only because the code no longer parses.
        var result = await EvalScorer.FixesAsync(
            RethrowCase.ToSourceFile(), Review(Comment(suggestion: "            throw")), Roslyn);

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Equal(["suggestion for CA2200 on line 16 breaks the syntax"], result.Problems);
    }

    [Fact]
    public async Task Fixes_skips_comments_without_a_suggestion()
    {
        var result = await EvalScorer.FixesAsync(RethrowCase.ToSourceFile(), Review(Comment()), Roslyn);

        Assert.Equal((0, 0), (result.Passed, result.Total));
        Assert.Equal("-", result.ToString());
    }

    // ---- Offered ----

    private static readonly ExpectedFinding Expected = new("CA2200", 16);

    [Fact]
    public void Offered_passes_when_the_finding_has_a_fix()
    {
        var result = EvalScorer.Offered([Expected], Review(Comment(suggestion: "throw;")));

        Assert.Equal((1, 1), (result.Passed, result.Total));
        Assert.Empty(result.Problems);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Offered_reports_a_missing_fix(string? suggestion)
    {
        var result = EvalScorer.Offered([Expected], Review(Comment(suggestion: suggestion)));

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Equal(["no working fix for CA2200 on line 16"], result.Problems);
    }

    [Fact]
    public void Offered_needs_the_fix_on_the_right_line_and_rule()
    {
        var otherRule = Comment(suggestion: "throw;") with { RuleId = "RP0001" };

        var result = EvalScorer.Offered([Expected], Review(Comment(suggestion: "throw;", line: 17), otherRule));

        Assert.Equal((0, 1), (result.Passed, result.Total));
    }

    [Fact]
    public void Offered_counts_each_finding()
    {
        var result = EvalScorer.Offered([Expected, new("CA2200", 20)], Review(Comment(suggestion: "throw;")));

        Assert.Equal((1, 2), (result.Passed, result.Total));
        Assert.Equal(["no working fix for CA2200 on line 20"], result.Problems);
    }

    // ---- Concise ----

    [Fact]
    public void Concise_passes_a_short_body_in_its_own_words()
    {
        var body = "throw ex; resets the stack trace. Debugging gets harder. Use throw; instead.";

        var result = EvalScorer.Concise(Review(Comment(body)), [Rethrow]);

        Assert.Equal((1, 1), (result.Passed, result.Total));
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void Concise_fails_a_body_with_more_than_three_sentences()
    {
        var body = "One. Two! Three? Four.";

        var result = EvalScorer.Concise(Review(Comment(body)), [Rethrow]);

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Single(result.Problems);
    }

    [Fact]
    public void Concise_commas_and_trailing_spaces_do_not_count_as_sentences()
    {
        // One sentence with commas, one more sentence, and a space at the end.
        var body = "This resets the stack trace, hides the real error, and slows debugging. Use throw; instead. ";

        var result = EvalScorer.Concise(Review(Comment(body)), [Rethrow]);

        Assert.Equal((1, 1), (result.Passed, result.Total));
    }

    [Fact]
    public void Concise_dots_inside_code_do_not_end_a_sentence()
    {
        var body = "Stream.Read can return fewer bytes than asked. Stream.ReadExactly fills the whole buffer.";

        var result = EvalScorer.Concise(Review(Comment(body)), [Rethrow]);

        Assert.Equal((1, 1), (result.Passed, result.Total));
    }

    [Fact]
    public void Concise_fails_a_body_that_repeats_the_roslyn_message()
    {
        var body = "RE-THROWING CAUGHT EXCEPTION CHANGES STACK INFORMATION.";

        var result = EvalScorer.Concise(Review(Comment(body)), [Rethrow]);

        Assert.Equal((0, 1), (result.Passed, result.Total));
        Assert.Single(result.Problems);
    }

    [Fact]
    public void Concise_counts_each_comment()
    {
        var good = Comment("Short and clear.");
        var tooLong = Comment("One. Two. Three. Four.");

        var result = EvalScorer.Concise(Review(good, tooLong), [Rethrow]);

        Assert.Equal((1, 2), (result.Passed, result.Total));
    }

    [Fact]
    public void Concise_with_no_comments_has_nothing_to_score()
    {
        var result = EvalScorer.Concise(Review(), []);

        Assert.Equal((0, 0), (result.Passed, result.Total));
    }
}
