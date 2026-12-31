using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class PatchLinesTests
{
    // GitHub patches use "\n". Joining lines here keeps the tests the same
    // even if Git checks this file out with Windows line endings.
    private static string Patch(params string[] lines) => string.Join("\n", lines);

    [Fact]
    public void Returns_the_new_file_numbers_of_added_lines()
    {
        var patch = Patch(
            "@@ -10,3 +10,5 @@",
            " unchanged",
            "+added one",
            "+added two",
            " unchanged",
            " unchanged");

        Assert.Equal(new[] { 11, 12 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void Removed_lines_do_not_move_the_new_file_counter()
    {
        var patch = Patch(
            "@@ -5,4 +5,3 @@",
            " unchanged",
            "-removed",
            "-removed",
            "+replacement",
            " unchanged");

        Assert.Equal(new[] { 6 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void Each_hunk_restarts_from_its_own_header()
    {
        var patch = Patch(
            "@@ -1,2 +1,3 @@",
            " unchanged",
            "+added",
            " unchanged",
            "@@ -40,2 +41,3 @@",
            " unchanged",
            " unchanged",
            "+added");

        Assert.Equal(new[] { 2, 43 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void A_header_may_leave_out_the_count()
    {
        // "+7" with no ",count" means the hunk covers one line.
        var patch = Patch(
            "@@ -7 +7 @@",
            "-old",
            "+new");

        Assert.Equal(new[] { 7 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void Every_line_of_a_new_file_is_changed()
    {
        var patch = Patch(
            "@@ -0,0 +1,3 @@",
            "+namespace Demo;",
            "+",
            "+public class Empty { }");

        Assert.Equal(new[] { 1, 2, 3 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void Ignores_the_no_newline_marker()
    {
        var patch = Patch(
            "@@ -1,1 +1,2 @@",
            " unchanged",
            "+added",
            "\\ No newline at end of file");

        Assert.Equal(new[] { 2 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void Text_after_the_header_does_not_confuse_the_parser()
    {
        // GitHub puts the enclosing code after the second "@@". It can contain "+" and digits.
        var patch = Patch(
            "@@ -20,2 +30,3 @@ int Add(int a, int b) => a + 99;",
            " unchanged",
            "+added",
            " unchanged");

        Assert.Equal(new[] { 31 }, PatchLines.ChangedLines(patch).Order());
    }

    [Fact]
    public void An_empty_patch_has_no_changed_lines()
    {
        Assert.Empty(PatchLines.ChangedLines(""));
    }
}
