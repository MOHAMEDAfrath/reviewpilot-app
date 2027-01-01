using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>RP0001: a catch block that silently swallows the exception.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyCatchAnalyzer : DiagnosticAnalyzer
{
    public const string RuleId = "RP0001";

    private static readonly DiagnosticDescriptor Rule = new(
        RuleId,
        title: "Empty catch block",
        messageFormat: "This catch block is empty, so the exception is silently ignored",
        category: "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeCatch, SyntaxKind.CatchClause);
    }

    private static void AnalyzeCatch(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;
        var catchDec = catchClause.Block;
        bool isStatement = catchDec.Statements.Count > 0;
        bool hasComments = catchDec.DescendantTrivia().Any(x => x.IsKind(SyntaxKind.SingleLineCommentTrivia) || x.IsKind(SyntaxKind.MultiLineCommentTrivia));
        if (hasComments) return;
        if (isStatement) return;
        if (IsCancellation(catchClause.Declaration?.Type)) return;
        context.ReportDiagnostic(Diagnostic.Create(Rule, catchClause.CatchKeyword.GetLocation()));
    }

    /// <summary>
    /// Cancelling work throws one of these on purpose, and usually there is nothing to handle.
    /// Compares only the name, because the rule must also work when types are unknown.
    /// </summary>
    private static bool IsCancellation(TypeSyntax? type)
    {
        var name = type is QualifiedNameSyntax qualified ? qualified.Right : type;
        return name is IdentifierNameSyntax
        {
            Identifier.ValueText: "OperationCanceledException" or "TaskCanceledException"
        };
    }
}
