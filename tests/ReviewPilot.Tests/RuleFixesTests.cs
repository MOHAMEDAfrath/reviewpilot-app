using ReviewPilot.Api.Analysis;
using ReviewPilot.Eval;

namespace ReviewPilot.Tests;

public class RuleFixesTests
{
    [Fact]
    public void Lists_only_rules_that_exist()
    {
        Assert.Empty(RuleFixes.WithoutOneLineFix.Except(RoslynReviewer.DefaultRuleIds));
    }

    [Theory]
    [InlineData("RP0006", true)]  // FirstOrDefault().Name
    [InlineData("CA2200", true)]  // throw ex;
    [InlineData("RP0001", false)] // empty catch
    [InlineData("CA2100", false)] // SQL needs its parameters too
    [InlineData("CA5404", false)] // ValidateIssuer = true also needs the right issuer
    public void Knows_which_rules_have_a_one_line_fix(string ruleId, bool expected)
    {
        Assert.Equal(expected, RuleFixes.HasOneLineFix(ruleId));
    }

    [Fact]
    public void The_eval_expects_a_fix_for_exactly_the_rules_that_can_have_one()
    {
        foreach (var evalCase in EvalCase.LoadAll())
            foreach (var expected in evalCase.Expected)
                Assert.True(RuleFixes.HasOneLineFix(expected.RuleId) == evalCase.ExampleFix is not null, evalCase.Name);
    }
}
