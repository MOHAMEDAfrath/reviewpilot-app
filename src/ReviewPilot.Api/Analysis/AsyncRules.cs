using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// RP0004: an async call without await. The compiler reports this too (CS4014), but only when it
/// can see the method. Here the method is in a file outside the PR, so its name has to do.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnawaitedCallAnalyzer() : CustomRule(Id,
    "Async call without await", "'{0}' is not awaited, so its errors are lost and the code continues before it is done")
{
    public const string Id = "RP0004";

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.ExpressionStatement];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        if (statement.Expression is InvocationExpressionSyntax call
            && NameOf(call) is { } name
            && name.EndsWith("Async", StringComparison.Ordinal)
            && KnownType(context, call) is null
            && IsInAsyncFunction(statement))
        {
            Report(context, call, name);
        }
    }
}

/// <summary>RP0005: waiting for a task with .Result, .Wait() or .GetAwaiter().GetResult().</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BlockingTaskAnalyzer() : CustomRule(Id,
    "Blocking on a task", "'{0}' blocks the thread until the task is done, which can deadlock; use await instead")
{
    public const string Id = "RP0005";

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.SimpleMemberAccessExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var member = (MemberAccessExpressionSyntax)context.Node;
        var name = member.Name.Identifier.ValueText;
        var task = name switch
        {
            "Result" or "Wait" => member.Expression,
            "GetResult" when member.Expression is InvocationExpressionSyntax
            { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetAwaiter" } awaiter } => awaiter.Expression,
            _ => null,
        };

        // In async code the built-in rule CA1849 reports it.
        if (task is null || IsInAsyncFunction(member)) return;
        if (KnownType(context, task) is not { Name: "Task" or "ValueTask" } type
            || type.ContainingNamespace?.ToDisplayString() != "System.Threading.Tasks") return;

        Report(context, member.Name, name);
    }
}
