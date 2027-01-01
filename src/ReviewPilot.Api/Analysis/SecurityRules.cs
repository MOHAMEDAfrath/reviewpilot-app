using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>RP0008: a password or key written to the log or the console.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LoggedSecretAnalyzer() : CustomRule(Id,
    "Secret in the log", "'{0}' looks like a secret and is written to the log, where many people and tools can read it")
{
    public const string Id = "RP0008";

    private static readonly string[] LogMethods =
    [
        "Log", "LogTrace", "LogDebug", "LogInformation", "LogWarning", "LogError", "LogCritical",
        "Verbose", "Debug", "Information", "Warning", "Error", "Fatal",
    ];

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.InvocationExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var call = (InvocationExpressionSyntax)context.Node;
        if (call.Expression is not MemberAccessExpressionSyntax member || !IsLog(member)) return;
        if (SecretText.IsTestFile(call.SyntaxTree.FilePath)) return;

        foreach (var value in call.ArgumentList.Arguments.SelectMany(a => LoggedValues(a.Expression)))
        {
            // "hasPassword" is a bool, so its value gives nothing away.
            if (NameOf(value) is { } name && SecretText.IsSecretName(name)
                && KnownType(context, value) is null or { SpecialType: SpecialType.System_String })
            {
                Report(context, value, name);
            }
        }
    }

    private static bool IsLog(MemberAccessExpressionSyntax member)
    {
        var method = member.Name.Identifier.ValueText;
        var receiver = NameOf(member.Expression) ?? "";
        return receiver == "Console" && (method is "Write" or "WriteLine")
            || LogMethods.Contains(method) && receiver.Contains("log", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The values themselves, also inside $"...". Not calls such as Hash(password).</summary>
    private static IEnumerable<ExpressionSyntax> LoggedValues(ExpressionSyntax argument) => argument switch
    {
        InterpolatedStringExpressionSyntax text => text.Contents.OfType<InterpolationSyntax>()
            .Select(i => i.Expression).Where(e => e is not InvocationExpressionSyntax),
        BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression) =>
            LoggedValues(sum.Left).Concat(LoggedValues(sum.Right)),
        InvocationExpressionSyntax => [],
        _ => [argument],
    };
}

/// <summary>RP0009: raw SQL built from text with EF Core or Dapper. CA2100 only knows plain ADO.NET.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class RawSqlAnalyzer() : CustomRule(Id,
    "SQL injection", "'{0}' gets SQL built from text, so a value can change the query (SQL injection); pass it as a parameter")
{
    public const string Id = "RP0009";

    private static readonly string[] EntityFramework =
        ["FromSqlRaw", "SqlQueryRaw", "ExecuteSqlRaw", "ExecuteSqlRawAsync", "ExecuteSqlCommand", "ExecuteSqlCommandAsync"];

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.InvocationExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var call = (InvocationExpressionSyntax)context.Node;
        if (call.Expression is not MemberAccessExpressionSyntax || NameOf(call) is not { } name) return;

        var isEntityFramework = EntityFramework.Contains(name);
        var isFromSql = name == "FromSql";
        if (!isEntityFramework && !isFromSql && !DapperMethod().IsMatch(name)) return;

        foreach (var argument in call.ArgumentList.Arguments.Take(2))
        {
            // FromSql($"...{value}") is safe: EF Core turns the values into parameters. Older versions
            // also take a string, and there the values are already part of the text.
            if (isFromSql && !IsPlainString(context, argument.Expression)) continue;

            var sql = Origin(context, argument.Expression);
            // Query and Execute are common names, so there the text has to look like SQL.
            if (HasUnsafeValue(context, sql) && (isEntityFramework || isFromSql || SqlStart().IsMatch(sql.ToString())))
            {
                Report(context, argument.Expression, name);
                return;
            }
        }
    }

    private static bool IsPlainString(SyntaxNodeAnalysisContext context, ExpressionSyntax expression) =>
        WithoutParentheses(expression) is not InterpolatedStringExpressionSyntax
        && KnownType(context, expression)?.SpecialType == SpecialType.System_String;

    /// <summary>For Query(sql): the text given to the local variable sql.</summary>
    private static ExpressionSyntax Origin(SyntaxNodeAnalysisContext context, ExpressionSyntax expression) =>
        expression is IdentifierNameSyntax
        && context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol is ILocalSymbol local
        && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(context.CancellationToken)
            is VariableDeclaratorSyntax { Initializer.Value: { } value }
            ? value
            : expression;

    private static bool HasUnsafeValue(SyntaxNodeAnalysisContext context, ExpressionSyntax sql) => WithoutParentheses(sql) switch
    {
        InterpolatedStringExpressionSyntax text =>
            text.Contents.OfType<InterpolationSyntax>().Any(i => IsUnsafe(context, i.Expression)),
        BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression) => new[] { sum.Left, sum.Right }
            .Any(part => WithoutParentheses(part) is BinaryExpressionSyntax or InterpolatedStringExpressionSyntax
                ? HasUnsafeValue(context, part)
                : IsUnsafe(context, part)),
        _ => false,
    };

    /// <summary>Constants, numbers, enums and Guids can't contain SQL.</summary>
    private static bool IsUnsafe(SyntaxNodeAnalysisContext context, ExpressionSyntax value) =>
        !context.SemanticModel.GetConstantValue(value, context.CancellationToken).HasValue
        && KnownType(context, value) is null or { IsValueType: false };

    [GeneratedRegex("^(Query|Execute)(First|Single|Multiple|Scalar|Reader)?(OrDefault)?(Async)?$")]
    private static partial Regex DapperMethod();

    [GeneratedRegex("^[$@\"\\s(]*(select|insert|update|delete|exec|with|merge)\\b", RegexOptions.IgnoreCase)]
    private static partial Regex SqlStart();
}

/// <summary>RP0010: a certificate check that always says yes.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CertificateCheckAnalyzer() : CustomRule(Id,
    "Certificate check switched off", "'{0}' accepts every certificate, so an attacker can read and change the traffic")
{
    public const string Id = "RP0010";

    protected override ImmutableArray<SyntaxKind> Kinds =>
        [SyntaxKind.SimpleAssignmentExpression, SyntaxKind.AddAssignmentExpression, SyntaxKind.SimpleMemberAccessExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        if (SecretText.IsTestFile(context.Node.SyntaxTree.FilePath)) return;

        if (context.Node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DangerousAcceptAnyServerCertificateValidator" } member)
            Report(context, member.Name, "DangerousAcceptAnyServerCertificateValidator");

        if (context.Node is AssignmentExpressionSyntax { Right: AnonymousFunctionExpressionSyntax check } assignment
            && NameOf(assignment.Left) is "ServerCertificateCustomValidationCallback" or "ServerCertificateValidationCallback"
                or "RemoteCertificateValidationCallback"
            && AlwaysTrue(check))
        {
            Report(context, assignment.Left, NameOf(assignment.Left));
        }
    }

    private static bool AlwaysTrue(AnonymousFunctionExpressionSyntax check) =>
        (check.ExpressionBody ?? (check.Block?.Statements is [ReturnStatementSyntax only] ? only.Expression : null))
            ?.IsKind(SyntaxKind.TrueLiteralExpression) == true;
}

/// <summary>RP0011: a cookie that is also sent without HTTPS.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InsecureCookieAnalyzer() : CustomRule(Id,
    "Cookie without HTTPS", "'{0}' lets the browser send this cookie without HTTPS, where others on the network can read it")
{
    public const string Id = "RP0011";

    protected override ImmutableArray<SyntaxKind> Kinds =>
        [SyntaxKind.SimpleAssignmentExpression, SyntaxKind.SimpleMemberAccessExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "None" } member
            && NameOf(member.Expression) == "CookieSecurePolicy")
        {
            Report(context, member, "CookieSecurePolicy.None");
        }

        if (context.Node is AssignmentExpressionSyntax assignment
            && NameOf(assignment.Left) == "Secure"
            && assignment.Right.IsKind(SyntaxKind.FalseLiteralExpression)
            && context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol?.ContainingType?.Name
                is "CookieOptions" or "Cookie")
        {
            Report(context, assignment, "Secure = false");
        }
    }
}

/// <summary>
/// RP0013: Newtonsoft.Json's TypeNameHandling lets the JSON choose which types are created.
/// The built-in rule (CA2326) needs the Newtonsoft package, which we don't have.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeNameHandlingAnalyzer() : CustomRule(Id,
    "Insecure deserialization", "'{0}' lets the JSON choose which types are created, so untrusted JSON can run code")
{
    public const string Id = "RP0013";

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.SimpleAssignmentExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        if (NameOf(assignment.Left) == "TypeNameHandling"
            && assignment.Right is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "All" or "Auto" or "Objects" or "Arrays" } value
            && NameOf(value.Expression) == "TypeNameHandling")
        {
            Report(context, value, value.ToString());
        }
    }
}
