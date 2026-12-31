using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>RP0002: an async void method, whose exceptions the caller can't catch.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidAnalyzer : DiagnosticAnalyzer
{
    public const string RuleId = "RP0002";

    private static readonly DiagnosticDescriptor Rule = new(
        RuleId,
        title: "Async void method",
        messageFormat: "'{0}' is async void, so the caller can't await it or catch its exceptions; return Task instead",
        category: "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;

        bool isAsync = method.Modifiers.Any(SyntaxKind.AsyncKeyword);
        bool isVoid = method.ReturnType.ToString() == "void";

        if (!isAsync || !isVoid) return;
        if (IsEventHandler(method)) return;

        context.ReportDiagnostic(Diagnostic.Create(
            Rule, method.Identifier.GetLocation(), method.Identifier.Text));
    }

    /// <summary>
    /// Event handlers, like Save_Click(object sender, EventArgs e), have to return void.
    /// </summary>
    private static bool IsEventHandler(MethodDeclarationSyntax method) =>
        method.ParameterList.Parameters is [_, var second]
        && second.Type?.ToString().TrimEnd('?').EndsWith("EventArgs", StringComparison.Ordinal) == true;
}
