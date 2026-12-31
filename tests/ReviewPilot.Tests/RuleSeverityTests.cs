using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Tests;

public class RuleSeverityTests
{
    [Fact]
    public void Every_rule_has_a_level_and_nothing_else_does()
    {
        // If this fails after adding a rule, give the new rule a level in RuleSeverity.
        Assert.Equal(RoslynReviewer.DefaultRuleIds.Order(), RuleSeverity.Levels.Keys.Order());
    }

    [Theory]
    [InlineData("CA2100", Severity.Critical)] // SQL injection
    [InlineData("RP0001", Severity.High)]     // empty catch
    [InlineData("CA2200", Severity.Medium)]   // throw ex;
    [InlineData("CA1869", Severity.Low)]      // new JSON options on every call
    public void Gives_a_rule_its_level(string ruleId, Severity expected)
    {
        Assert.Equal(expected, RuleSeverity.For(ruleId));
    }

    [Fact]
    public void An_unknown_rule_is_medium()
    {
        Assert.Equal(Severity.Medium, RuleSeverity.For("CA9999"));
    }
}
