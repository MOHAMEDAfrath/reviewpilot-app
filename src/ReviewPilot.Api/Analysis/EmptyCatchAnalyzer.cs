using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// RP0001: a catch block that silently swallows the exception.
/// RP0014: the same, but the try only deletes files. It has its own id because it is less serious,
/// and the severity is fixed per rule.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyCatchAnalyzer : DiagnosticAnalyzer
{
    public const string RuleId = "RP0001";
    public const string FileDeleteRuleId = "RP0014";

    private static readonly DiagnosticDescriptor Rule = new(
        RuleId,
        title: "Empty catch block",
        messageFormat: "This catch block is empty, so the exception is silently ignored",
        category: "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor FileDeleteRule = new(
        FileDeleteRuleId,
        title: "Ignored error while deleting a file",
        messageFormat: "This empty catch block hides that a file or folder could not be deleted, so it may stay on the disk",
        category: "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, FileDeleteRule];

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
        var rule = OnlyDeletesFiles(catchClause) ? FileDeleteRule : Rule;
        context.ReportDiagnostic(Diagnostic.Create(rule, catchClause.CatchKeyword.GetLocation()));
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

    /// <summary>try { File.Delete(path); } catch (IOException) { }, also with an "if" around the delete.</summary>
    private static bool OnlyDeletesFiles(CatchClauseSyntax catchClause) =>
        NameOf(catchClause.Declaration?.Type) is "IOException" or "UnauthorizedAccessException"
            or "FileNotFoundException" or "DirectoryNotFoundException"
        && catchClause.Parent is TryStatementSyntax tryStatement
        && IsFileDelete(tryStatement.Block);

    private static bool IsFileDelete(StatementSyntax statement) => statement switch
    {
        BlockSyntax block => block.Statements.Count > 0 && block.Statements.All(IsFileDelete),
        IfStatementSyntax { Else: null } ifStatement => IsFileDelete(ifStatement.Statement),
        // Only File and Directory: "orders.Delete(order)" can be anything.
        ExpressionStatementSyntax
        {
            Expression: InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Delete", Expression: var target }
            }
        } => NameOf(target) is "File" or "Directory",
        _ => false
    };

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

    private static bool IsSpecific(ExpressionSyntax type) =>
        NameOf(type) is not (null or "Exception" or "SystemException");

    /// <summary>"Exception" for both "Exception" and "System.Exception". It also works for unknown types.</summary>
    private static string? NameOf(ExpressionSyntax? type) => type switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => null
    };
}
