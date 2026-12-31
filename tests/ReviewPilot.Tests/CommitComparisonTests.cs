using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class CommitComparisonTests
{
    private static readonly ChangedFile Order = new("src/Order.cs", "modified", "@@ -4,2 +4,3 @@\n a\n+b\n c");

    [Fact]
    public void Returns_the_changed_lines_of_each_file()
    {
        var basket = new ChangedFile("src/Basket.cs", "added", "@@ -0,0 +1,2 @@\n+a\n+b");

        var lines = CommitComparison.ChangedLines("ahead", [Order, basket]);

        Assert.NotNull(lines);
        Assert.Equal([5], lines["src/Order.cs"]);
        Assert.Equal([1, 2], lines["src/Basket.cs"].Order());
    }

    [Fact]
    public void The_same_commit_has_no_changed_lines()
    {
        Assert.Empty(CommitComparison.ChangedLines("identical", [])!);
    }

    [Theory]
    [InlineData("diverged")] // rebase, or an amended commit
    [InlineData("behind")]   // force push back to an older commit
    public void A_rewritten_history_has_no_answer(string status)
    {
        Assert.Null(CommitComparison.ChangedLines(status, [Order]));
    }

    [Fact]
    public void Skips_files_without_a_text_diff()
    {
        var lines = CommitComparison.ChangedLines("ahead", [new ChangedFile("logo.png", "added", null), Order]);

        Assert.Equal(["src/Order.cs"], lines!.Keys);
    }
}
