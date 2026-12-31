using System.Text.RegularExpressions;

namespace ReviewPilot.Api.Analysis;

/// <summary>Decides whether a name and a value look like a hardcoded secret. Used by RP0003.</summary>
public static partial class SecretText
{
    // No plain "token": it has too many harmless uses.
    private static readonly string[] SecretWords =
        ["password", "passwd", "pwd", "secret", "apikey", "accesstoken"];

    /// <summary>
    /// True if the name ends with a secret word, in any case and with or without underscores
    /// or dashes: dbPassword, _password, API_KEY. Not passwordLabel.
    /// </summary>
    public static bool IsSecretName(string name)
    {
        var letters = name.Replace("_", "").Replace("-", "");
        return SecretWords.Any(word => letters.EndsWith(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// False for text that is clearly not a secret: empty, a sentence, a placeholder such as
    /// "&lt;your-key&gt;" or "***", or only the name of a field, such as "Password".
    /// </summary>
    public static bool IsRealValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (value.Contains(' ')) return false;             // a sentence, such as an error message
        if (value[0] is '<' or '{') return false;          // a placeholder: <your-key>, {password}
        if (value.Distinct().Count() == 1) return false;   // a placeholder: ***, xxxxxxxx
        if (IsSecretName(value)) return false;             // only the name of a field: Password
        if (value.EndsWith("token", StringComparison.OrdinalIgnoreCase)) return false; // also a name: user_token
        return true;
    }

    /// <summary>True for a connection string with a password in it: "Server=db;Password=...".</summary>
    public static bool HasConnectionPassword(string text) =>
        text.Count(c => c == '=') > 1 // a server or user as well, not only a password
        && ConnectionPassword().Match(text) is { Success: true } match
        && IsRealValue(match.Groups["value"].Value.Trim());

    /// <summary>True for files such as tests/Shop/OrderTests.cs or Shop.Tests/Fakes.cs.</summary>
    public static bool IsTestFile(string path) => TestPath().IsMatch(path.Replace('\\', '/'));

    [GeneratedRegex(@"(^|;)\s*(password|pwd)\s*=(?<value>[^;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionPassword();

    // A folder called "tests" or "Shop.Tests", or a file ending in Test.cs or Tests.cs (not Latest.cs).
    [GeneratedRegex(@"(^|[/._-])[Tt]ests?/|Tests?\.cs$")]
    private static partial Regex TestPath();
}
