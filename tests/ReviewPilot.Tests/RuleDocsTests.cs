using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Tests;

public class RuleDocsTests
{
    public static TheoryData<string> Rules() => [.. RoslynReviewer.DefaultRuleIds];

    [Theory]
    [MemberData(nameof(Rules))]
    public void Every_rule_links_to_an_official_page(string ruleId)
    {
        var url = new Uri(RuleDocs.UrlFor(ruleId)!);

        Assert.Equal("https", url.Scheme);
        Assert.Contains(url.Host, new[] { "learn.microsoft.com", "cheatsheetseries.owasp.org" });
    }

    [Theory]
    [InlineData("CA2200", "https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2200")]
    [InlineData("CS1717", "https://learn.microsoft.com/dotnet/csharp/misc/cs1717")]
    [InlineData("RP0003", "https://learn.microsoft.com/aspnet/core/security/app-secrets")]
    [InlineData("CA9999", null)] // not one of our rules
    public void Gives_the_page_of_a_rule(string ruleId, string? expected)
    {
        Assert.Equal(expected, RuleDocs.UrlFor(ruleId));
    }
}
