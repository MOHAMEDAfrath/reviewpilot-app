using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>RP0003: a password, API key or other secret written in the code.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedSecretAnalyzer : DiagnosticAnalyzer
{
    public const string RuleId = "RP0003";

    // Names only the variable, never the value: the message must not copy the secret.
    private static readonly DiagnosticDescriptor Rule = new(
        RuleId,
        title: "Hardcoded secret",
        messageFormat: "{0} looks like a hardcoded secret; move it to configuration and change it, because it stays in the Git history",
        category: "Security",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeVariable, SyntaxKind.VariableDeclarator); // also fields and constants
        context.RegisterSyntaxNodeAction(AnalyzeProperty, SyntaxKind.PropertyDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeAssignment, SyntaxKind.SimpleAssignmentExpression);
        context.RegisterSyntaxNodeAction(AnalyzeText, SyntaxKind.StringLiteralExpression);
    }

    /// <summary>var password = "..."; or a field or constant.</summary>
    private static void AnalyzeVariable(SyntaxNodeAnalysisContext context)
    {
        var variable = (VariableDeclaratorSyntax)context.Node;
        Check(context, variable.Identifier, variable.Initializer?.Value);
    }

    /// <summary>public string ApiKey { get; set; } = "...";</summary>
    private static void AnalyzeProperty(SyntaxNodeAnalysisContext context)
    {
        var property = (PropertyDeclarationSyntax)context.Node;
        Check(context, property.Identifier, property.Initializer?.Value ?? property.ExpressionBody?.Expression);
    }

    /// <summary>options.ClientSecret = "..."; also inside new Options { ClientSecret = "..." }.</summary>
    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext context)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        SimpleNameSyntax? target = assignment.Left switch
        {
            MemberAccessExpressionSyntax member => member.Name, // options.ClientSecret
            SimpleNameSyntax simple => simple,                  // ClientSecret
            _ => null,
        };

        if (target is not null)
            Check(context, target.Identifier, assignment.Right);
    }

    /// <summary>"Server=db;Password=...", whatever the variable is called.</summary>
    private static void AnalyzeText(SyntaxNodeAnalysisContext context)
    {
        var literal = (LiteralExpressionSyntax)context.Node;
        if (SecretText.HasConnectionPassword(literal.Token.ValueText))
            Report(context, literal.GetLocation(), "The password in this connection string");
    }

    private static void Check(SyntaxNodeAnalysisContext context, SyntaxToken name, ExpressionSyntax? value)
    {
        if (value is not LiteralExpressionSyntax literal || !literal.IsKind(SyntaxKind.StringLiteralExpression)) return;

        var text = literal.Token.ValueText;
        if (!SecretText.IsSecretName(name.ValueText) || !SecretText.IsRealValue(text)) return;
        if (SecretText.HasConnectionPassword(text)) return; // AnalyzeText reports it

        Report(context, name.GetLocation(), $"'{name.ValueText}'");
    }

    private static void Report(SyntaxNodeAnalysisContext context, Location location, string what)
    {
        // Fake passwords are normal in tests.
        if (SecretText.IsTestFile(context.Node.SyntaxTree.FilePath)) return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, what));
    }
}
