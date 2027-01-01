using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Api.Analysis;

/// <summary>One problem Roslyn found, on a line the PR changed. Line is 1-based.</summary>
public sealed record Finding(string Path, int Line, string RuleId, string Message);

public interface IRoslynReviewer
{
    /// <summary>Runs the analyzers and returns findings on changed lines only.</summary>
    Task<IReadOnlyList<Finding>> AnalyzeAsync(
        IReadOnlyList<SourceFile> files, CancellationToken cancellationToken = default);
}

/// <param name="ruleIds">Rules to turn on and report; every other diagnostic is dropped.
/// Null reports whatever the analyzers report by default.</param>
public sealed class RoslynReviewer(
    IEnumerable<DiagnosticAnalyzer> analyzers,
    ILogger<RoslynReviewer> logger,
    IReadOnlySet<string>? ruleIds = null) : IRoslynReviewer
{
    // The assemblies of the .NET runtime this app runs on, so Roslyn knows types
    // like string and Task. Loaded once, on first use, because there are hundreds.
    // The "references" folder adds types from packages that our rules need, like SqlCommand.
    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new(() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Concat(PackageReferences())
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray());

    /// <summary>The build copies these DLLs (see the csproj). They are only read, never run.</summary>
    private static string[] PackageReferences()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "references");
        var paths = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.dll") : [];
        return paths.Length > 0
            ? paths
            : throw new InvalidOperationException($"No reference DLLs found in {folder}. Check the build copies them.");
    }

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    // Modern projects switch on "implicit usings", so their files don't say "using System;".
    // Without these lines Roslyn doesn't know what Task or Exception is, and many rules find nothing.
    private static readonly SyntaxTree ImplicitUsings = CSharpSyntaxTree.ParseText(
        string.Concat(new[]
        {
            "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Net.Http",
            "System.Net.Http.Json", "System.Threading", "System.Threading.Tasks",
            "Microsoft.AspNetCore.Builder", "Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Http",
            "Microsoft.AspNetCore.Routing", "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.DependencyInjection", "Microsoft.Extensions.Hosting", "Microsoft.Extensions.Logging",
        }.Select(name => $"global using {name};\n")),
        ParseOptions,
        path: "ReviewPilot.ImplicitUsings.cs");

    private readonly ImmutableArray<DiagnosticAnalyzer> _analyzers = [.. analyzers];

    // Like "dotnet_diagnostic.CA2200.severity = warning" in .editorconfig: many CA rules
    // are off by default, so switch on exactly the ones we want.
    private readonly CSharpCompilationOptions _options =
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithSpecificDiagnosticOptions(
                ruleIds?.ToDictionary(id => id, _ => ReportDiagnostic.Warn) ?? []);

    /// <summary>Every rule ReviewPilot reports: the built-in ones and our own.</summary>
    public static readonly IReadOnlySet<string> DefaultRuleIds =
        new HashSet<string>(NetAnalyzerRules.RuleIds)
        {
            EmptyCatchAnalyzer.RuleId, EmptyCatchAnalyzer.FileDeleteRuleId, AsyncVoidAnalyzer.RuleId, HardcodedSecretAnalyzer.RuleId,
        }
        .Union(CompilerRules.RuleIds)
        .Union(CustomRules.All.Select(rule => rule.RuleId))
        .ToHashSet();

    /// <summary>The analyzers and rules ReviewPilot runs on every pull request.</summary>
    public static RoslynReviewer CreateDefault(ILogger<RoslynReviewer> logger) =>
        new(
            [new EmptyCatchAnalyzer(), new AsyncVoidAnalyzer(), new HardcodedSecretAnalyzer(), .. CustomRules.All, .. NetAnalyzerRules.Load()],
            logger,
            DefaultRuleIds);

    /// <summary>Roslyn only reads the text here. Nothing from the PR is built or run.</summary>
    internal static CSharpCompilation CreateCompilation(
        IReadOnlyList<SourceFile> files, CSharpCompilationOptions options, CancellationToken cancellationToken = default) =>
        CSharpCompilation.Create(
            "ReviewPilotAnalysis",
            files.Select(f => Parse(f, cancellationToken)).Append(ImplicitUsings),
            References.Value,
            options);

    internal static SyntaxTree Parse(SourceFile file, CancellationToken cancellationToken = default) =>
        CSharpSyntaxTree.ParseText(file.Text, ParseOptions, file.Path, cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<Finding>> AnalyzeAsync(
        IReadOnlyList<SourceFile> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
            return [];

        var compilation = CreateCompilation(files, _options, cancellationToken);

        // Compiler errors are left out: errors like "type not found" are expected,
        // because we only have the changed files, not the whole project.
        var diagnostics = await compilation
            .WithAnalyzers(_analyzers)
            .GetAnalyzerDiagnosticsAsync(cancellationToken);

        // The compiler's own warnings, but only the ones we picked (CompilerRules).
        if (ruleIds is not null)
            diagnostics = diagnostics.AddRange(compilation.GetDiagnostics(cancellationToken)
                .Where(d => d.Id.StartsWith("CS", StringComparison.Ordinal) && ruleIds.Contains(d.Id)));

        var changedLines = files.ToDictionary(f => f.Path, f => f.ChangedLines);
        var findings = new List<Finding>();
        foreach (var diagnostic in diagnostics)
        {
            // AD0001 means an analyzer threw. Roslyn catches it, so log it or it goes unnoticed.
            if (diagnostic.Id == "AD0001")
            {
                logger.LogWarning("An analyzer failed: {Message}",
                    diagnostic.GetMessage(CultureInfo.InvariantCulture));
                continue;
            }

            if (ruleIds is not null && !ruleIds.Contains(diagnostic.Id))
                continue;

            if (!diagnostic.Location.IsInSource)
                continue;

            var span = diagnostic.Location.GetLineSpan();
            var line = span.StartLinePosition.Line + 1; // Roslyn counts from 0, GitHub from 1

            if (changedLines.TryGetValue(span.Path, out var lines) && lines.Contains(line)
                && !FalseAlarms.Contains(diagnostic, compilation))
            {
                findings.Add(new Finding(
                    span.Path, line, diagnostic.Id, diagnostic.GetMessage(CultureInfo.InvariantCulture)));
            }
        }

        return [.. findings.Distinct().OrderBy(f => f.Path, StringComparer.Ordinal).ThenBy(f => f.Line)];
    }
}
