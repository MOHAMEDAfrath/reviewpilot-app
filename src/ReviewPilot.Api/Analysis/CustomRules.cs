using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>ReviewPilot's own rules from RP0004 on: bugs the built-in rules don't find.</summary>
public static class CustomRules
{
    public static readonly ImmutableArray<CustomRule> All =
    [
        new UnawaitedCallAnalyzer(), new BlockingTaskAnalyzer(), new NullResultAnalyzer(),
        new IntegerDivisionAnalyzer(), new LoggedSecretAnalyzer(), new RawSqlAnalyzer(),
        new CertificateCheckAnalyzer(), new InsecureCookieAnalyzer(), new SharedCollectionAnalyzer(),
        new TypeNameHandlingAnalyzer(),
    ];
}

/// <summary>The part every custom rule needs, so each rule holds only its own check.</summary>
public abstract class CustomRule(string id, string title, string message) : DiagnosticAnalyzer
{
    private readonly DiagnosticDescriptor _rule =
        new(id, title, message, "ReviewPilot", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public string RuleId => _rule.Id;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [_rule];

    protected abstract ImmutableArray<SyntaxKind> Kinds { get; }

    protected abstract void Check(SyntaxNodeAnalysisContext context);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Check, Kinds);
    }

    protected void Report(SyntaxNodeAnalysisContext context, SyntaxNode node, string? name = null) =>
        context.ReportDiagnostic(Diagnostic.Create(_rule, node.GetLocation(), name));

    /// <summary>The last name: "Save" for Save(), repo.Save() and repo?.Save().</summary>
    protected static string? NameOf(ExpressionSyntax? expression) => expression switch
    {
        InvocationExpressionSyntax call => NameOf(call.Expression),
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => null,
    };

    protected static ExpressionSyntax WithoutParentheses(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax inner)
            expression = inner.Expression;
        return expression;
    }

    /// <summary>The type, or null when it lives in a file we can't see.</summary>
    protected static ITypeSymbol? KnownType(SyntaxNodeAnalysisContext context, ExpressionSyntax expression) =>
        context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is { TypeKind: not TypeKind.Error } type
            ? type
            : null;

    /// <summary>Is this code directly inside an async method, local function or lambda?</summary>
    protected static bool IsInAsyncFunction(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(a =>
            a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax
                or AccessorDeclarationSyntax) switch
        {
            MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
            AnonymousFunctionExpressionSyntax lambda => lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            _ => false,
        };
}
