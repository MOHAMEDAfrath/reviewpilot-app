namespace ReviewPilot.Api.Analysis;

/// <summary>
/// The official page about each rule, so developers don't have to trust the AI's explanation.
/// The links come from here and never from Gemini, which could invent one.
/// </summary>
public static class RuleDocs
{
    private const string Learn = "https://learn.microsoft.com/dotnet/";
    private const string QualityRules = Learn + "fundamentals/code-analysis/quality-rules/";
    private const string CompilerMessages = Learn + "csharp/language-reference/compiler-messages/";

    /// <summary>Our own rules have no official page, so these are about the same problem.</summary>
    private static readonly IReadOnlyDictionary<string, string> Pages = new Dictionary<string, string>
    {
        [EmptyCatchAnalyzer.RuleId] = Learn + "standard/exceptions/best-practices-for-exceptions",
        [EmptyCatchAnalyzer.FileDeleteRuleId] = Learn + "standard/exceptions/best-practices-for-exceptions",
        [AsyncVoidAnalyzer.RuleId] = Learn + "csharp/asynchronous-programming/async-return-types",
        [HardcodedSecretAnalyzer.RuleId] = "https://learn.microsoft.com/aspnet/core/security/app-secrets",
        [UnawaitedCallAnalyzer.Id] = CompilerMessages + "async-await-errors",
        [BlockingTaskAnalyzer.Id] = Learn + "csharp/asynchronous-programming/async-scenarios",
        [NullResultAnalyzer.Id] = CompilerMessages + "nullable-warnings",
        [IntegerDivisionAnalyzer.Id] = Learn + "csharp/language-reference/operators/arithmetic-operators",
        [LoggedSecretAnalyzer.Id] = "https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html",
        [RawSqlAnalyzer.Id] = "https://learn.microsoft.com/ef/core/querying/sql-queries",
        [CertificateCheckAnalyzer.Id] = QualityRules + "ca5359",
        [InsecureCookieAnalyzer.Id] = QualityRules + "ca5382",
        [SharedCollectionAnalyzer.Id] = Learn + "standard/collections/thread-safe/",
        [TypeNameHandlingAnalyzer.Id] = QualityRules + "ca2326",

        // Compiler warnings that share a page with others.
        ["CS0162"] = CompilerMessages + "jump-statement-errors",
        ["CS0251"] = CompilerMessages + "array-declaration-errors",
        ["CS0652"] = CompilerMessages + "overloaded-operator-errors",
        ["CS0659"] = CompilerMessages + "overloaded-operator-errors",
        ["CS4014"] = CompilerMessages + "async-await-errors",
        ["CS8509"] = CompilerMessages + "pattern-matching-warnings",
    };

    /// <summary>Null for an unknown rule, such as a removed one in an old review.</summary>
    public static string? UrlFor(string ruleId)
    {
        if (Pages.TryGetValue(ruleId, out var page)) return page;
        if (NetAnalyzerRules.RuleIds.Contains(ruleId)) return QualityRules + ruleId.ToLowerInvariant();
        if (CompilerRules.RuleIds.Contains(ruleId)) return $"{Learn}csharp/misc/{ruleId.ToLowerInvariant()}";
        return null;
    }
}
