using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class HardcodedSecretAnalyzerTests
{
    /// <summary>Analyzes a class with this code on line 4, in which every line counts as changed.</summary>
    private static Task<IReadOnlyList<Finding>> AnalyzeAsync(string code, string path = "Demo.cs")
    {
        var reviewer = new RoslynReviewer([new HardcodedSecretAnalyzer()], NullLogger<RoslynReviewer>.Instance);
        string[] lines = ["using System;", "class Demo", "{", code, "}"];
        return reviewer.AnalyzeAsync(
            [new SourceFile(path, string.Join("\n", lines), Enumerable.Range(1, lines.Length).ToHashSet())]);
    }

    [Theory]
    [InlineData("""void Connect() { var password = "Summer2026!"; }""", "password")]
    [InlineData("""private string _apiKey = "k3y-9f2a";""", "_apiKey")]
    [InlineData("""const string ClientSecret = "9f2a7c";""", "ClientSecret")]
    public async Task Reports_a_variable_field_or_constant(string code, string name)
    {
        var finding = Assert.Single(await AnalyzeAsync(code));

        Assert.Equal(HardcodedSecretAnalyzer.RuleId, finding.RuleId);
        Assert.Equal(4, finding.Line);
        Assert.StartsWith($"'{name}' looks like a hardcoded secret", finding.Message);
    }

    [Theory]
    [InlineData("""public string ApiKey { get; set; } = "k3y-9f2a";""")]
    [InlineData("""public string ApiKey => "k3y-9f2a";""")]
    [InlineData("""void Set(Options o) { o.ApiKey = "k3y-9f2a"; }""")]
    [InlineData("""Options Create() => new Options { ApiKey = "k3y-9f2a" };""")]
    public async Task Reports_a_property_or_an_assignment(string code)
    {
        Assert.StartsWith("'ApiKey' looks like", Assert.Single(await AnalyzeAsync(code)).Message);
    }

    [Theory]
    [InlineData("""private string _db = "Server=db;User Id=sa;Password=Summer2026!";""")]
    [InlineData("""private string _password = "Server=db;Pwd=Summer2026!";""")] // reported once, not twice
    public async Task Reports_a_password_in_a_connection_string(string code)
    {
        var finding = Assert.Single(await AnalyzeAsync(code));

        Assert.StartsWith("The password in this connection string looks like", finding.Message);
        Assert.DoesNotContain("Summer2026!", finding.Message);
    }

    [Theory]
    [InlineData("""private string _db = "Server=db;Integrated Security=true";""")]
    [InlineData("""private string _db = "Server=db;Password=;User Id=sa";""")]
    [InlineData("""private string _db = "Server=db;Password=<password>";""")]
    [InlineData("""string Db(string password) => $"Server=db;Password={password}";""")]
    public async Task Ignores_a_connection_string_without_a_real_password(string code)
    {
        Assert.Empty(await AnalyzeAsync(code));
    }

    [Theory]
    [InlineData("tests/Shop/Fakes.cs", false)]
    [InlineData("src/Shop.Tests/Fakes.cs", false)]
    [InlineData("src/Shop/OrderTests.cs", false)]
    [InlineData("src/Shop/Latest.cs", true)]
    [InlineData("src/Contest/Order.cs", true)]
    public async Task Skips_test_files(string path, bool reported)
    {
        Assert.Equal(reported, (await AnalyzeAsync("""private string _password = "Summer2026!";""", path)).Any());
    }

    [Fact]
    public async Task Never_repeats_the_secret()
    {
        var finding = Assert.Single(await AnalyzeAsync("""private string _password = "Summer2026!";"""));

        Assert.DoesNotContain("Summer2026!", finding.Message);
    }

    [Theory]
    [InlineData("""private string _password;""")]                                          // no value at all
    [InlineData("""void Connect(string[] config) { var password = config[0]; }""")]       // not fixed text
    [InlineData("""private string _password = Environment.GetEnvironmentVariable("DB");""")]
    [InlineData("""private int _password = 12345;""")]                                    // not text
    [InlineData("""private string _passwordLabel = "Summer2026!";""")]                    // harmless name
    [InlineData("""private string _password = "";""")]                                    // harmless value
    public async Task Ignores_everything_else(string code)
    {
        Assert.Empty(await AnalyzeAsync(code));
    }
}
