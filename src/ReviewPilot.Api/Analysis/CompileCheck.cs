using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// Does a change add a compiler error? There are nearly always some errors, because types from the
/// rest of the project are missing, so only errors that weren't there before the change count.
/// </summary>
public sealed class CompileCheck(IReadOnlyList<SourceFile> files)
{
    // Made once and only when needed. Swapping one file reuses the others, so a check is cheap.
    private readonly Lazy<CSharpCompilation> _before = new(() => RoslynReviewer.CreateCompilation(
        files, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)));

    private readonly Dictionary<string, HashSet<string>> _errorsBefore = [];

    /// <summary>Looks only at the changed file, not at the other files that use it.</summary>
    public bool AddsError(SourceFile changed)
    {
        var oldTree = _before.Value.SyntaxTrees.First(tree => tree.FilePath == changed.Path);
        if (!_errorsBefore.TryGetValue(changed.Path, out var errorsBefore))
            _errorsBefore[changed.Path] = errorsBefore = Errors(_before.Value, oldTree);

        var newTree = RoslynReviewer.Parse(changed);
        return !Errors(_before.Value.ReplaceSyntaxTree(oldTree, newTree), newTree).IsSubsetOf(errorsBefore);
    }

    private static HashSet<string> Errors(CSharpCompilation compilation, SyntaxTree tree) =>
        [.. compilation.GetSemanticModel(tree).GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => $"{d.Id}: {d.GetMessage(CultureInfo.InvariantCulture)}")];
}
