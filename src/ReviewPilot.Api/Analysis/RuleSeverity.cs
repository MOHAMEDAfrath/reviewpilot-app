using System.Text.Json.Serialization;

namespace ReviewPilot.Api.Analysis;

/// <summary>How serious a finding is, from least to most. Sent as text ("High") in JSON, not as a number.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Severity>))]
public enum Severity
{
    /// <summary>Slower or less clear code.</summary>
    Low,

    /// <summary>Causes trouble in some situations, or makes bugs hard to trace.</summary>
    Medium,

    /// <summary>Likely wrong results, lost errors or a crash.</summary>
    High,

    /// <summary>Attackers could use it.</summary>
    Critical,
}

/// <summary>
/// A fixed level for each rule. Gemini never chooses it, so it is always the same.
/// What each rule means is in <see cref="NetAnalyzerRules"/>, <see cref="CompilerRules"/> and the custom analyzers.
/// </summary>
public static class RuleSeverity
{
    public static readonly IReadOnlyDictionary<string, Severity> Levels = new Dictionary<string, Severity>
    {
        [HardcodedSecretAnalyzer.RuleId] = Severity.Critical,
        ["CA2100"] = Severity.Critical,
        ["CA5351"] = Severity.Critical,
        [RawSqlAnalyzer.Id] = Severity.Critical,
        [CertificateCheckAnalyzer.Id] = Severity.Critical,
        [TypeNameHandlingAnalyzer.Id] = Severity.Critical,
        ["CA2300"] = Severity.Critical,
        ["CA3006"] = Severity.Critical,
        ["CA5389"] = Severity.Critical,
        ["CA5390"] = Severity.Critical,
        ["CA5405"] = Severity.Critical,

        [EmptyCatchAnalyzer.RuleId] = Severity.High,
        [AsyncVoidAnalyzer.RuleId] = Severity.High,
        ["CA5350"] = Severity.High,
        ["CA2012"] = Severity.High,
        ["CA2013"] = Severity.High,
        ["CA2014"] = Severity.High,
        ["CA2021"] = Severity.High,
        ["CA2022"] = Severity.High,
        ["CA2241"] = Severity.High,
        ["CA2242"] = Severity.High,
        ["CA2247"] = Severity.High,
        [UnawaitedCallAnalyzer.Id] = Severity.High,
        [NullResultAnalyzer.Id] = Severity.High,
        [IntegerDivisionAnalyzer.Id] = Severity.High,
        [LoggedSecretAnalyzer.Id] = Severity.High,
        [SharedCollectionAnalyzer.Id] = Severity.High,
        ["CA2011"] = Severity.High,
        ["CA2018"] = Severity.High,
        ["CA2019"] = Severity.High,
        ["CA2025"] = Severity.High,
        ["CA2248"] = Severity.High,
        ["CA2259"] = Severity.High,
        ["CA2261"] = Severity.High,
        ["CA2350"] = Severity.High,
        ["CA5358"] = Severity.High,
        ["CA5364"] = Severity.High,
        ["CA5379"] = Severity.High,
        ["CA5380"] = Severity.High,
        ["CA5387"] = Severity.High,
        ["CA5397"] = Severity.High,
        ["CA5404"] = Severity.High,
        ["CS0251"] = Severity.High,
        ["CS0472"] = Severity.High,
        ["CS0642"] = Severity.High,
        ["CS0652"] = Severity.High,
        ["CS0665"] = Severity.High,
        ["CS1718"] = Severity.High,
        ["CS4014"] = Severity.High,

        ["CA2200"] = Severity.Medium,
        ["CA2016"] = Severity.Medium,
        ["CA1849"] = Severity.Medium,
        ["CA1806"] = Severity.Medium,
        ["CA1001"] = Severity.Medium,
        ["CA2017"] = Severity.Medium,
        ["CA2219"] = Severity.Medium,
        ["CA2245"] = Severity.Medium,
        [BlockingTaskAnalyzer.Id] = Severity.Medium,
        [InsecureCookieAnalyzer.Id] = Severity.Medium,
        ["CA1065"] = Severity.Medium,
        ["CA1069"] = Severity.Medium,
        ["CA1851"] = Severity.Medium,
        ["CA2000"] = Severity.Medium,
        ["CA2002"] = Severity.Medium,
        ["CA2023"] = Severity.Medium,
        ["CA2024"] = Severity.Medium,
        ["CA2027"] = Severity.Medium,
        ["CA2213"] = Severity.Medium,
        ["CA2214"] = Severity.Medium,
        ["CA2215"] = Severity.Medium,
        ["CA2244"] = Severity.Medium,
        ["CA2246"] = Severity.Medium,
        ["CA2264"] = Severity.Medium,
        ["CA2265"] = Severity.Medium,
        ["CS0162"] = Severity.Medium,
        ["CS0659"] = Severity.Medium,
        ["CS1717"] = Severity.Medium,
        ["CS8509"] = Severity.Medium,

        ["CA1854"] = Severity.Low,
        ["CA1869"] = Severity.Low,
        ["CA2201"] = Severity.Low,
        ["CA2208"] = Severity.Low,
        ["CA2254"] = Severity.Low,
        [EmptyCatchAnalyzer.FileDeleteRuleId] = Severity.Low,
        ["CA1827"] = Severity.Low,
        ["CA1828"] = Severity.Low,
        ["CA1829"] = Severity.Low,
        ["CA1841"] = Severity.Low,
        ["CA1853"] = Severity.Low,
        ["CA1864"] = Severity.Low,
        ["CA1868"] = Severity.Low,
        ["CA1871"] = Severity.Low,
        ["CA2028"] = Severity.Low,
    };

    /// <summary>The level of a rule. Medium for an unknown one, such as a removed rule in an old review.</summary>
    public static Severity For(string ruleId) => Levels.GetValueOrDefault(ruleId, Severity.Medium);
}
