using System.Text.Json;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Eval;

/// <summary>A finding the case was written to trigger.</summary>
public sealed record ExpectedFinding(string RuleId, int Line);

/// <summary>
/// One evaluation case: a C# file with planted bugs (eval/cases/&lt;name&gt;/Input.cs)
/// and the findings it should produce (case.json).
/// </summary>
public sealed record EvalCase(string Name, string Description, string Text, IReadOnlyList<ExpectedFinding> Expected)
{
    /// <summary>
    /// A one-line fix that works, so Gemini should offer one too (not necessarily the same one).
    /// Null if a missing fix is fine: it needs several lines, or a decision by the developer.
    /// </summary>
    public string? ExampleFix { get; init; }

    /// <summary>The path the file pretends to have in the PR.</summary>
    public string Path => $"src/{Name}/Input.cs";

    /// <summary>
    /// The case as a brand-new file in a PR: one hunk where every line is added.
    /// It goes through the same code as a real PR (PatchLines, DiffText).
    /// </summary>
    public string Patch
    {
        get
        {
            var lines = Text.Split('\n');
            return $"@@ -0,0 +1,{lines.Length} @@\n" + string.Join("\n", lines.Select(l => "+" + l));
        }
    }

    public SourceFile ToSourceFile() => new(Path, Text, PatchLines.ChangedLines(Patch));

    public string Diff => DiffText.Build([new ChangedFile(Path, "added", Patch)], int.MaxValue);

    private sealed record CaseFile(string Description, List<ExpectedFinding> Expected, string? ExampleFix);

    public static EvalCase Load(string folder)
    {
        var caseFile = JsonSerializer.Deserialize<CaseFile>(
            File.ReadAllText(System.IO.Path.Combine(folder, "case.json")), JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException($"{folder}/case.json is empty.");

        // "\n" like GitHub patches, and no trailing newline, so line numbers match the editor.
        var text = File.ReadAllText(System.IO.Path.Combine(folder, "Input.cs"))
            .ReplaceLineEndings("\n")
            .TrimEnd('\n');

        return new EvalCase(new DirectoryInfo(folder).Name, caseFile.Description, text, caseFile.Expected)
        {
            ExampleFix = caseFile.ExampleFix,
        };
    }

    /// <summary>Every case under eval/cases, in name order.</summary>
    public static IReadOnlyList<EvalCase> LoadAll() =>
        [.. Directory.GetDirectories(RepoPaths.Cases).Order(StringComparer.Ordinal).Select(Load)];
}

public static class RepoPaths
{
    /// <summary>The repository root: the first folder above the running program with ReviewPilot.slnx.</summary>
    public static string Root { get; } = FindRoot();

    public static string Cases => Path.Combine(Root, "eval", "cases");
    public static string Results => Path.Combine(Root, "eval", "results");
    public static string ApiSettings => Path.Combine(Root, "src", "ReviewPilot.Api", "appsettings.json");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ReviewPilot.slnx")))
                return dir.FullName;
        }

        throw new InvalidOperationException("Run this from inside the ReviewPilot repository.");
    }
}
