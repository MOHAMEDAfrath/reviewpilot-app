using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class SourceFileSelectionTests
{
    private static ChangedFile File(string name, string status = "modified", string? patch = "@@ -1 +1 @@\n+x") =>
        new(name, status, patch);

    private static string[] Names(IEnumerable<ChangedFile> files) => files.Select(f => f.Name).ToArray();

    [Fact]
    public void Keeps_only_csharp_files()
    {
        var files = new[]
        {
            File("src/Order.cs"),
            File("README.md"),
            File("src/App.csproj"),
            File("Views/Index.cshtml"), // ends with "cs" + "html", not ".cs"
        };

        Assert.Equal(new[] { "src/Order.cs" }, Names(SourceFileSelection.Select(files, maxFiles: 10)));
    }

    [Fact]
    public void The_extension_check_ignores_case()
    {
        var files = new[] { File("Legacy/OLD.CS") };

        Assert.Equal(new[] { "Legacy/OLD.CS" }, Names(SourceFileSelection.Select(files, maxFiles: 10)));
    }

    [Fact]
    public void Skips_removed_files()
    {
        // A deleted file has nothing at the head commit to download.
        var files = new[] { File("Old.cs", status: "removed"), File("New.cs", status: "added") };

        Assert.Equal(new[] { "New.cs" }, Names(SourceFileSelection.Select(files, maxFiles: 10)));
    }

    [Fact]
    public void Keeps_renamed_files()
    {
        var files = new[] { File("Renamed.cs", status: "renamed") };

        Assert.Equal(new[] { "Renamed.cs" }, Names(SourceFileSelection.Select(files, maxFiles: 10)));
    }

    [Fact]
    public void Skips_files_without_a_patch()
    {
        // GitHub sends no patch for very large diffs, so we can't tell which lines changed.
        var files = new[] { File("Huge.cs", patch: null), File("Small.cs") };

        Assert.Equal(new[] { "Small.cs" }, Names(SourceFileSelection.Select(files, maxFiles: 10)));
    }

    [Fact]
    public void Stops_at_the_limit_and_keeps_the_first_files()
    {
        var files = new[] { File("A.cs"), File("notes.txt"), File("B.cs"), File("C.cs") };

        // The limit counts selected files, so notes.txt doesn't use up a place.
        Assert.Equal(new[] { "A.cs", "B.cs" }, Names(SourceFileSelection.Select(files, maxFiles: 2)));
    }

    [Fact]
    public void No_files_gives_an_empty_list()
    {
        Assert.Empty(SourceFileSelection.Select([], maxFiles: 10));
    }
}
