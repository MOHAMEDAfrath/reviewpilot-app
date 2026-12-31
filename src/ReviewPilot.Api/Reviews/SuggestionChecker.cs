using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Api.Reviews;

/// <summary>
/// Roslyn checks Gemini's fixes: put each suggestion in place of its line and analyse again.
/// The live app drops the fixes that fail; the eval counts them. Nothing is built or run.
/// </summary>
public static class SuggestionChecker
{
    /// <summary>The same review, without the fixes that don't work. Their comments stay.</summary>
    public static async Task<ReviewResult> RemoveBrokenAsync(
        ReviewResult review, IReadOnlyList<SourceFile> files, IRoslynReviewer roslyn)
    {
        var problems = await FindProblemsAsync(review.Comments, files, roslyn);
        return problems.Count == 0
            ? review
            : review with
            {
                Comments = [.. review.Comments.Select(c => problems.ContainsKey(c) ? c with { Suggestion = null } : c)]
            };
    }

    /// <summary>
    /// What is wrong with each fix that fails. A fix passes if its finding is gone and it adds no new
    /// compiler errors (otherwise replacing the line with rubbish would also remove the finding).
    /// </summary>
    public static async Task<IReadOnlyDictionary<ReviewComment, string>> FindProblemsAsync(
        IReadOnlyList<ReviewComment> comments, IReadOnlyList<SourceFile> files, IRoslynReviewer roslyn)
    {
        var problems = new Dictionary<ReviewComment, string>();
        var fileByPath = files.ToDictionary(f => f.Path);
        var toAnalyse = new List<ReviewComment>();
        var compileCheck = new CompileCheck(files);

        foreach (var comment in comments.Where(c => !string.IsNullOrWhiteSpace(c.Suggestion)).Distinct())
        {
            if (!fileByPath.TryGetValue(comment.Path, out var file))
                problems[comment] = "is for a file we don't have";
            else if (SyntaxErrors(Apply(file, [comment]).Text) > SyntaxErrors(file.Text))
                problems[comment] = "breaks the syntax";
            else if (compileCheck.AddsError(Apply(file, [comment])))
                problems[comment] = "doesn't compile";
            else
                toAnalyse.Add(comment);
        }

        // All fixes at once, so there is usually one extra Roslyn run. Two fixes for the same
        // line can't be tried together: the second one goes into the next round.
        var rounds = toAnalyse
            .GroupBy(c => (c.Path, c.Line))
            .SelectMany(sameLine => sameLine.Select((comment, round) => (comment, round)))
            .GroupBy(x => x.round, x => x.comment);

        foreach (var round in rounds)
        {
            var fixes = round.ToLookup(c => c.Path);
            // Files without a fix come along too: the others may use their types.
            var findings = await roslyn.AnalyzeAsync([.. files.Select(f => Apply(f, [.. fixes[f.Path]]))]);

            foreach (var comment in round)
            {
                var lines = NewLines(comment, fixes[comment.Path]);
                if (findings.Any(f => f.Path == comment.Path && f.RuleId == comment.RuleId && lines.Contains(f.Line)))
                    problems[comment] = "doesn't fix it";
            }
        }

        return problems;
    }

    /// <summary>The file with these fixes in it. Only the new lines count as changed.</summary>
    private static SourceFile Apply(SourceFile file, IReadOnlyList<ReviewComment> fixes)
    {
        var lines = file.Text.Split('\n');
        foreach (var fix in fixes)
            lines[fix.Line - 1] = fix.Suggestion!;

        return file with
        {
            Text = string.Join("\n", lines),
            ChangedLines = fixes.SelectMany(fix => NewLines(fix, fixes)).ToHashSet(),
        };
    }

    /// <summary>Where a fix ends up: a fix of several lines moves everything below it down.</summary>
    private static IReadOnlyList<int> NewLines(ReviewComment fix, IEnumerable<ReviewComment> allInFile)
    {
        var start = fix.Line + allInFile.Where(other => other.Line < fix.Line).Sum(other => LineCount(other) - 1);
        return [.. Enumerable.Range(start, LineCount(fix))];
    }

    private static int LineCount(ReviewComment fix) => fix.Suggestion!.Split('\n').Length;

    private static int SyntaxErrors(string text) =>
        CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Latest))
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error);
}
