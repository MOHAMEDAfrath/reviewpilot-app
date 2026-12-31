using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class FixProgressTests
{
    [Theory]
    [InlineData("A", "A", 0, 1)]           // still there
    [InlineData("A", "", 1, 1)]            // gone
    [InlineData("A B C", "B", 2, 3)]       // two of three are gone
    [InlineData("A A A", "A", 2, 3)]       // the same rule three times, one is left
    [InlineData("A B", "B B B", 1, 2)]     // B has more now than reported: that can't undo the fix of A
    [InlineData("A", "B", 1, 1)]           // B was never reported, so it isn't counted
    [InlineData("", "A", 0, 0)]            // nothing was reported yet
    [InlineData("", "", 0, 0)]
    public void Counts_the_reported_issues_that_are_gone(string reported, string foundNow, int isFixed, int total)
    {
        Assert.Equal(new FixProgress(isFixed, total), FixProgress.Compare(Rules(reported), Rules(foundNow)));
    }

    private static string[] Rules(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
