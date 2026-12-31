using System.Text.RegularExpressions;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// Replaces passwords and keys in code with *** before the code is sent to Gemini. It works on plain
/// text, because a diff isn't complete C#. It recognises a secret by its name, so it can miss some.
/// </summary>
public static partial class SecretHider
{
    public const string Mask = "***";

    public static string Hide(string code)
    {
        // var password = "..."; and the like
        var hidden = NamedValue().Replace(code, match =>
            ShouldHide(match.Groups["name"].Value, match.Groups["value"].Value) ? WithoutValue(match) : match.Value);

        // "Server=db;Password=..."
        return ConnectionPassword().Replace(hidden, match =>
            ShouldHide(match.Groups["name"].Value, match.Groups["value"].Value.Trim()) ? WithoutValue(match) : match.Value);
    }

    /// <summary>
    /// True if the value must not be sent: the name is the name of a secret (password, API_KEY),
    /// and the value is a real one, not a placeholder such as "&lt;your-key&gt;".
    /// </summary>
    public static bool ShouldHide(string name, string value)
    {
        return SecretText.IsSecretName(name) && SecretText.IsRealValue(value);
    }

    /// <summary>The matched text with *** in place of the value, and everything else as it was.</summary>
    private static string WithoutValue(Match match)
    {
        var value = match.Groups["value"];
        var start = value.Index - match.Index;
        return match.Value[..start] + Mask + match.Value[(start + value.Length)..];
    }

    // A name, then = or == or => or : and a text on the same line. Between them there can be { get; set; }
    // (a property) or "] (settings["ApiKey"]). A comma counts after a name in quotes: { "ApiKey", "..." }.
    [GeneratedRegex("""(?<name>[\w-]+)"?\]?[ \t]*(\{[^{}"\r\n]*\})?[ \t]*(=>|==?|:|(?<="),)[ \t]*[@$]*"+(?<value>(\\.|[^"\\\r\n])+)""")]
    private static partial Regex NamedValue();

    // Password=... inside a text: after the opening quote or a semicolon.
    [GeneratedRegex("""(?<=[";])\s*(?<name>password|pwd)\s*=(?<value>[^;"\r\n]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionPassword();
}
