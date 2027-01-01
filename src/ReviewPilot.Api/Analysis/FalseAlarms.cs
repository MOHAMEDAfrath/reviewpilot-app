using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// Findings of the built-in rules that are wrong in a way we know. Each pattern here was seen on
/// real code. When in doubt the finding stays: hiding a real bug is worse than a false alarm.
/// </summary>
public static class FalseAlarms
{
    public static bool Contains(Diagnostic diagnostic, Compilation compilation)
    {
        if (diagnostic.Id is not ("CA2000" or "CA2025") || diagnostic.Location.SourceTree is not { } tree)
            return false;

        var node = tree.GetRoot().FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        return diagnostic.Id == "CA2000"
            ? IsClientFromFactory(node, compilation.GetSemanticModel(tree))
            : IsAwaitedBeforeDispose(node);
    }

    /// <summary>
    /// CA2000: IHttpClientFactory looks after the connections itself, so its clients don't have to be disposed.
    /// </summary>
    private static bool IsClientFromFactory(SyntaxNode node, SemanticModel model) =>
        node is InvocationExpressionSyntax
        && model.GetSymbolInfo(node).Symbol is IMethodSymbol { Name: "CreateClient" } method
        && method.ContainingType.ToDisplayString() is
            "System.Net.Http.IHttpClientFactory" or "System.Net.Http.HttpClientFactoryExtensions";

    /// <summary>
    /// CA2025: the task is kept in a variable, and the same block waits for it before anything can be disposed:
    /// <code>
    /// using var client = ...;
    /// var a = LoadAsync(client);
    /// var b = LoadAsync(client);
    /// await Task.WhenAll(a, b);
    /// </code>
    /// The rule only understands an await on the call itself.
    /// </summary>
    private static bool IsAwaitedBeforeDispose(SyntaxNode node)
    {
        if (node.FirstAncestorOrSelf<StatementSyntax>() is not LocalDeclarationStatementSyntax
            {
                Parent: BlockSyntax block,
                Declaration.Variables: [{ Identifier.ValueText: var task }],
            } declaration)
            return false;

        foreach (var statement in block.Statements.Skip(block.Statements.IndexOf(declaration) + 1))
        {
            if (AwaitedValue(statement) is { } awaited && WaitsFor(awaited, task))
                return true;
            if (CanLeaveOrDispose(statement))
                return false;
        }

        return false;
    }

    /// <summary>x in "await x;", "y = await x;", "var y = await x;" and "return await x;". Otherwise null.</summary>
    private static ExpressionSyntax? AwaitedValue(StatementSyntax statement)
    {
        var value = statement switch
        {
            ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment } => assignment.Right,
            ExpressionStatementSyntax expression => expression.Expression,
            LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: var initial }] } => initial,
            ReturnStatementSyntax { Expression: { } returned } => returned,
            _ => null,
        };
        if (value is not AwaitExpressionSyntax { Expression: var awaited })
            return null;

        return awaited is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ConfigureAwait", Expression: var inner }
            }
            ? inner
            : awaited;
    }

    /// <summary>The task itself, or Task.WhenAll with the task in it. Not WhenAny: that waits for only one.</summary>
    private static bool WaitsFor(ExpressionSyntax awaited, string task) =>
        IsVariable(awaited, task)
        || awaited is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax
            {
                Expression: IdentifierNameSyntax { Identifier.ValueText: "Task" },
                Name.Identifier.ValueText: "WhenAll",
            },
            ArgumentList.Arguments: var arguments,
        }
        && arguments.Any(a => IsVariable(a.Expression, task));

    private static bool IsVariable(ExpressionSyntax expression, string name) =>
        expression is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == name;

    /// <summary>
    /// Can this statement end the block, or dispose something, while the task is still running?
    /// Another await can: if it throws, nobody waits for our task any more.
    /// </summary>
    private static bool CanLeaveOrDispose(StatementSyntax statement) =>
        statement.DescendantNodesAndSelf().Any(node =>
            node is AwaitExpressionSyntax or ReturnStatementSyntax or ThrowStatementSyntax or ThrowExpressionSyntax
                or BreakStatementSyntax or ContinueStatementSyntax or GotoStatementSyntax or YieldStatementSyntax
            || node is IdentifierNameSyntax { Identifier.ValueText: "Dispose" or "DisposeAsync" or "Close" });
}
