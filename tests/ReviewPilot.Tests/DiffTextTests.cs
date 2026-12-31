using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class DiffTextTests
{
    [Fact]
    public void Lists_each_file_but_shows_only_C_sharp()
    {
        var text = DiffText.Build(
            [
                new("A.cs", "modified", "+var x = 1;"),
                new("Huge.cs", "added", null),
                new("README.md", "modified", "+Hello"),
            ], maxChars: 1000);

        Assert.Equal(
            "File: A.cs (modified)\n+var x = 1;\n\n" +
            "File: Huge.cs (added)\n(no text diff)\n\n" +
            "File: README.md (modified)\n(not a C# file, so its content is not shown)\n\n", text);
    }

    [Fact]
    public void Cuts_a_large_diff_and_says_so()
    {
        var text = DiffText.Build([new("A.cs", "modified", new string('x', 500))], maxChars: 100);

        Assert.Equal(100 + DiffText.CutNotice.Length, text.Length);
        Assert.EndsWith(DiffText.CutNotice, text);
    }
}
