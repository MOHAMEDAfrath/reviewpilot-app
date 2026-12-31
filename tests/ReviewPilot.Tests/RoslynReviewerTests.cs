using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class RoslynReviewerTests
{
    private readonly RoslynReviewer _reviewer =
        new([new EveryClassAnalyzer()], NullLogger<RoslynReviewer>.Instance);

    [Fact]
    public async Task Drops_findings_on_lines_the_pr_did_not_change()
    {
        var file = new SourceFile("Demo.cs", "class Old { }\n\nclass New { }", new HashSet<int> { 3 });

        var findings = await _reviewer.AnalyzeAsync([file]);

        Assert.Equal([new Finding("Demo.cs", 3, "TEST01", "Class New")], findings);
    }

    [Fact]
    public async Task Findings_carry_their_file_path()
    {
        var files = new[]
        {
            new SourceFile("src/B.cs", "class B { }", new HashSet<int> { 1 }),
            new SourceFile("src/A.cs", "class A { }", new HashSet<int> { 1 }),
        };

        var findings = await _reviewer.AnalyzeAsync(files);

        Assert.Equal(new[] { "src/A.cs", "src/B.cs" }, findings.Select(f => f.Path));
    }

    [Fact]
    public async Task Compiler_errors_are_not_findings()
    {
        // OrderService doesn't exist: we only see the changed files, so that's normal.
        var file = new SourceFile(
            "Demo.cs", "class Demo { OrderService _s = new(); int x = \"text\"; }", new HashSet<int> { 1 });

        var findings = await _reviewer.AnalyzeAsync([file]);

        Assert.Equal(["TEST01"], findings.Select(f => f.RuleId));
    }

    [Fact]
    public async Task Rules_outside_the_allowlist_are_dropped()
    {
        var reviewer = new RoslynReviewer(
            [new EveryClassAnalyzer()], NullLogger<RoslynReviewer>.Instance, ruleIds: new HashSet<string>());
        var file = new SourceFile("Demo.cs", "class Demo { }", new HashSet<int> { 1 });

        Assert.Empty(await reviewer.AnalyzeAsync([file]));
    }

    [Fact]
    public async Task No_files_gives_no_findings()
    {
        Assert.Empty(await _reviewer.AnalyzeAsync([]));
    }

    /// <summary>Test-only analyzer: reports every class, so the pipeline can be tested on its own.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    private sealed class EveryClassAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new(
            "TEST01", "Class", "Class {0}", "Test", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(c =>
            {
                var declaration = (ClassDeclarationSyntax)c.Node;
                c.ReportDiagnostic(Diagnostic.Create(
                    Rule, declaration.Identifier.GetLocation(), declaration.Identifier.Text));
            }, SyntaxKind.ClassDeclaration);
        }
    }
}
