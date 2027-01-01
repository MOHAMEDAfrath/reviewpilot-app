namespace ReviewPilot.Api.Analysis;

/// <summary>
/// Which rules can be fixed by replacing one line. Gemini doesn't decide this: when it had to, it
/// either gave up on easy fixes or guessed, and a wrong fix is only one click away from being accepted.
/// </summary>
public static class RuleFixes
{
    /// <summary>
    /// Rules that get an explanation but never a suggested fix, because the right one needs
    /// several lines, or something only the developer knows.
    /// </summary>
    public static readonly IReadOnlySet<string> WithoutOneLineFix = new HashSet<string>
    {
        // Only the developer knows what should happen, or which value was meant.
        EmptyCatchAnalyzer.RuleId, // log it, rethrow it or handle it?
        EmptyCatchAnalyzer.FileDeleteRuleId, // does it matter that the file is still there?
        HardcodedSecretAnalyzer.RuleId, // where should the secret be stored?
        CertificateCheckAnalyzer.Id, // which certificates are fine?
        "CA5390", // where should the key be stored?
        "CA5405", // which tokens are valid?
        "CA5404", // which issuer and audience are right? Without them, "true" refuses every token
        "CA3006", // which programs may be started?
        "CA2241", // which value belongs in the empty placeholder?
        "CA2245", // which value did you mean to assign?
        "CS1717", // same
        "CS1718", // what did you mean to compare with?
        "CS0251", // which index?
        "CS0472", // what was the check for?
        "CS0652", // which number?
        "CA2264", // what was the check for?
        "CA2021", // which type?
        "CA2248", // which enum?
        "CA2244", // which of the two values?
        "CA1069", // which number should the second name have?
        "CS8509", // what should the missing case return?
        "CS0162", // delete the code, or make it reachable?

        // Changing the algorithm makes stored hashes or encrypted data unreadable.
        "CA5350", "CA5351", "CA5358", "CA5379", "CA5387",

        // More than one line has to change.
        "CA2100", // the query and its parameters
        SharedCollectionAnalyzer.Id, // the field, not the line that uses it
        "CA2300", "CA2350", // another serializer
        "CA5389", // check the path before extracting
        "CA5380", // remove the certificate code
        "CA2012", // use the ValueTask only once
        "CA2014", // move stackalloc out of the loop
        "CA2011", // needs a field behind the property
        "CA2019", "CA2259", // how the field is set up
        "CA2025", // wait for the task before disposing
        "CA1001", "CA2213", "CA2215", // a Dispose method
        "CA2002", // a separate lock object
        "CA2214", // move the call out of the constructor
        "CA2219", "CA1065", // move the throw
        "CA1851", // store the list first
        "CA2024", // the whole reading loop
        "CA2027", // cancel the delay
        "CA2246", // two statements
        "CS0659", // write GetHashCode
        "CA1869", // a static field
        "CA1853", "CA1864", "CA1868", "CA2028", // the check and the line after it
    };

    public static bool HasOneLineFix(string ruleId) => !WithoutOneLineFix.Contains(ruleId);
}
