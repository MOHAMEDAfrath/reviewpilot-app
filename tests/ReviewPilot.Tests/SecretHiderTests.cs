using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class SecretHiderTests
{
    // ---- ShouldHide ----

    [Theory]
    [InlineData("dbPassword", "Summer2026!", true)]
    [InlineData("API_KEY", "k3y-9f2a", true)]
    [InlineData("userName", "Summer2026!", false)]    // not the name of a secret
    [InlineData("password", "<your-password>", false)] // not a real value
    [InlineData("password", "", false)]
    public void Hides_a_real_value_with_a_secret_name(string name, string value, bool expected)
    {
        Assert.Equal(expected, SecretHider.ShouldHide(name, value));
    }

    // ---- Hide ----

    [Theory]
    [InlineData("""var password = "Summer2026!";""", """var password = "***";""")]
    [InlineData("""var password="Summer2026!";""", """var password="***";""")]
    [InlineData("""private const string ApiKey = @"Summer2026!";""", """private const string ApiKey = @"***";""")]
    [InlineData("""public string Password { get; set; } = "Summer2026!";""", """public string Password { get; set; } = "***";""")]
    [InlineData("""public string ApiKey => "Summer2026!";""", """public string ApiKey => "***";""")]
    [InlineData("""new Options { ClientSecret = "Summer2026!", Host = "db" }""", """new Options { ClientSecret = "***", Host = "db" }""")]
    [InlineData("""Connect(host: "db", password: "Summer2026!");""", """Connect(host: "db", password: "***");""")]
    [InlineData("""settings["ApiKey"] = "Summer2026!";""", """settings["ApiKey"] = "***";""")]
    [InlineData("""{ "ApiKey", "Summer2026!" }""", """{ "ApiKey", "***" }""")]
    [InlineData("""if (password == "Summer2026!")""", """if (password == "***")""")]
    [InlineData("""var password = "Sum\"mer2026!";""", """var password = "***";""")] // a quote inside the value
    [InlineData("""var db = "Server=db;Password=Summer2026!;User Id=sa";""", """var db = "Server=db;Password=***;User Id=sa";""")]
    [InlineData("""var db = $"Server={host};Pwd=Summer2026!";""", """var db = $"Server={host};Pwd=***";""")]
    public void Hides_the_value_and_nothing_else(string code, string expected)
    {
        Assert.Equal(expected, SecretHider.Hide(code));
    }

    [Theory]
    [InlineData("""var password = config["Db"];""")]
    [InlineData("""var password = "";""")]
    [InlineData("""var userName = "alice";""")]
    [InlineData("""var passwordLabel = "Summer2026!";""")]
    [InlineData("""logger.LogInformation("Sign-in for {UserName} with {Password}", userName, password);""")]
    [InlineData("""var db = $"Server=db;Password={password}";""")]
    [InlineData("""throw new ArgumentException("Password is wrong", nameof(password));""")]
    public void Leaves_harmless_code_alone(string code)
    {
        Assert.Equal(code, SecretHider.Hide(code));
    }

    [Fact]
    public void No_secret_is_in_the_message_to_Gemini()
    {
        // Added and deleted lines, a test file, and a settings file that Roslyn never sees.
        var diff = DiffText.Build(
        [
            new("src/Mail.cs", "modified", "@@ -1,1 +1,1 @@\n-var password = \"Old-Winter1\";\n+var password = \"Summer2026!\";"),
            new("tests/MailTests.cs", "added", "@@ -0,0 +1,1 @@\n+const string ApiKey = \"k3y-9f2a\";"),
            new("appsettings.json", "modified", "@@ -1,1 +1,1 @@\n+  \"Mail\": \"s3cret-value\""),
        ], maxChars: 10_000);

        var message = GeminiReviewer.BuildUserMessage(diff, []);

        foreach (var secret in new[] { "Old-Winter1", "Summer2026!", "k3y-9f2a", "s3cret-value" })
            Assert.DoesNotContain(secret, message);
        Assert.Contains("+var password = \"***\";", message);
        Assert.Contains("appsettings.json", message);
        Assert.Contains("real secret, not as a placeholder", message);
    }

    [Fact]
    public void Gemini_gets_no_note_when_nothing_is_hidden()
    {
        Assert.EndsWith("</diff>", GeminiReviewer.BuildUserMessage("+var x = 1;", []));
    }

    [Fact]
    public void A_secret_is_hidden_before_a_long_diff_is_cut()
    {
        const string start = "File: A.cs (added)\n+var password = \"Summ"; // the cut would be inside the password

        var diff = DiffText.Build([new("A.cs", "added", "+var password = \"Summer2026!\";")], maxChars: start.Length);

        Assert.DoesNotContain("Summ", diff);
    }
}
