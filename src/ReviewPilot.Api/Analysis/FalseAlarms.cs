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
        if (diagnostic.Id is not ("CA1849" or "CA2000" or "CA2025" or "CA2100") || diagnostic.Location.SourceTree is not { } tree)
            return false;

        var node = tree.GetRoot().FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        return diagnostic.Id switch
        {
            "CA1849" => IsProgramStart(node, compilation.GetSemanticModel(tree)),
            "CA2000" => IsReturned(node) || IsClientFromFactory(node, compilation.GetSemanticModel(tree)),
            "CA2025" => IsAwaitedBeforeDispose(node),
            _ => IsSqlHelper(node, compilation.GetSemanticModel(tree)),
        };
    }

    /// <summary>
    /// CA1849: "app.Run();" in Program.cs. It is meant to block until the app stops, and nothing else waits for that thread.
    /// </summary>
    private static bool IsProgramStart(SyntaxNode node, SemanticModel model) =>
        node is InvocationExpressionSyntax
        && model.GetSymbolInfo(node).Symbol is IMethodSymbol { Name: "Run" } method
        && method.ContainingType.ToDisplayString() is "Microsoft.AspNetCore.Builder.WebApplication"
            or "Microsoft.Extensions.Hosting.HostingAbstractionsHostExtensions"
        && node.Ancestors().FirstOrDefault(a => a is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax
            or BaseMethodDeclarationSyntax or GlobalStatementSyntax)
            is GlobalStatementSyntax or MethodDeclarationSyntax { Identifier.ValueText: "Main" };

    /// <summary>
    /// CA2000: the object itself is returned, so the caller has to dispose it. The rule knows this for
    /// "return new X();" but not always for a choice: "return kind switch { 1 => await A(), _ => new X() };"
    /// </summary>
    private static bool IsReturned(SyntaxNode node)
    {
        while (node.Parent is ParenthesizedExpressionSyntax
               or SwitchExpressionArmSyntax
               || node.Parent is SwitchExpressionSyntax choice && choice.GoverningExpression != node
               || node.Parent is ConditionalExpressionSyntax condition && condition.Condition != node)
            node = node.Parent;

        return node.Parent is ReturnStatementSyntax or ArrowExpressionClauseSyntax;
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
    /// CA2100: a helper like Run(string sql, params SqlParameter[] values) that passes the SQL on unchanged.
    /// Callers can keep text and values apart, which is the right way. Without the second
    /// parameter the finding stays, because then the values can only be in the text.
    /// </summary>
    private static bool IsSqlHelper(SyntaxNode node, SemanticModel model)
    {
        var text = node switch
        {
            BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [var first, ..] } => first.Expression,
            AssignmentExpressionSyntax assignment => assignment.Right,
            _ => null,
        };
        if (text is null || model.GetSymbolInfo(text).Symbol is not IParameterSymbol { ContainingSymbol: IMethodSymbol method } sql)
            return false;

        var isChanged = node.FirstAncestorOrSelf<MemberDeclarationSyntax>()!.DescendantNodes()
            .OfType<AssignmentExpressionSyntax>().Any(a => IsVariable(a.Left, sql.Name));
        return !isChanged && method.Parameters.Any(p => HoldsSqlParameters(p.Type));
    }

    /// <summary>SqlParameter and the like, or an array or list of them.</summary>
    private static bool HoldsSqlParameters(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => HoldsSqlParameters(array.ElementType),
        INamedTypeSymbol { TypeArguments: [var item] } => HoldsSqlParameters(item),
        _ => type.ToDisplayString() == "System.Data.IDataParameter"
            || type.AllInterfaces.Any(i => i.ToDisplayString() == "System.Data.IDataParameter"),
    };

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
