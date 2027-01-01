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
        if (HasFallback(catchClause)) return;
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

    /// <summary>
    /// The error is handled after the catch instead of inside it: the try returns a value when it works,
    /// so the code below the catch is the backup plan. Only for named exceptions: a catch for every
    /// exception also hides the errors nobody thought of.
    /// </summary>
    private static bool HasFallback(CatchClauseSyntax catchClause) =>
        NamesTheException(catchClause)
        && catchClause.Parent is TryStatementSyntax { Parent: BlockSyntax block } tryStatement
        && EndsWithReturnedValue(tryStatement.Block)
        && block.Statements.Last() != tryStatement;

    private static bool EndsWithReturnedValue(StatementSyntax? statement) => statement switch
    {
        ReturnStatementSyntax { Expression: not null } => true,
        BlockSyntax block => EndsWithReturnedValue(block.Statements.LastOrDefault()),
        UsingStatementSyntax usingStatement => EndsWithReturnedValue(usingStatement.Statement),
        // "if (found) return value;" and then the code below the catch.
        IfStatementSyntax ifStatement => EndsWithReturnedValue(ifStatement.Statement),
        _ => false
    };

    /// <summary>catch (IOException), or catch (Exception ex) when (ex is IOException or JsonException).</summary>
    private static bool NamesTheException(CatchClauseSyntax catchClause) =>
        catchClause.Declaration is { } declaration
        && (IsSpecific(declaration.Type)
            || (catchClause.Filter is { } filter && ChecksForSpecificType(filter.FilterExpression)));

    private static bool ChecksForSpecificType(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax inner => ChecksForSpecificType(inner.Expression),
        BinaryExpressionSyntax check when check.IsKind(SyntaxKind.IsExpression) => IsSpecific(check.Right),
        BinaryExpressionSyntax either when either.IsKind(SyntaxKind.LogicalOrExpression) =>
            ChecksForSpecificType(either.Left) && ChecksForSpecificType(either.Right),
        IsPatternExpressionSyntax check => IsSpecific(check.Pattern),
        _ => false
    };

    /// <summary>"is not IOException" lets everything else through, so "not" is never specific.</summary>
    private static bool IsSpecific(PatternSyntax pattern) => pattern switch
    {
        ParenthesizedPatternSyntax inner => IsSpecific(inner.Pattern),
        BinaryPatternSyntax either when either.IsKind(SyntaxKind.OrPattern) =>
            IsSpecific(either.Left) && IsSpecific(either.Right),
        // Without type information, Roslyn reads the type name in "is A or B" as a constant.
        ConstantPatternSyntax { Expression: NameSyntax or MemberAccessExpressionSyntax } constant =>
            IsSpecific(constant.Expression),
        TypePatternSyntax type => IsSpecific(type.Type),
        DeclarationPatternSyntax declaration => IsSpecific(declaration.Type),
        _ => false
    };

    /// <summary>Compares only the name, so it also works for "System.Exception" and unknown types.</summary>
    private static bool IsSpecific(ExpressionSyntax type)
    {
        var name = type switch
        {
            QualifiedNameSyntax qualified => qualified.Right,
            MemberAccessExpressionSyntax member => member.Name,
            AliasQualifiedNameSyntax alias => alias.Name,
            _ => type
        };
        return name is SimpleNameSyntax { Identifier.ValueText: not ("Exception" or "SystemException") };
    }
}
