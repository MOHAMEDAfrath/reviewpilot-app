using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class EmptyCatchAnalyzerTests
{
    /// <summary>Analyzes the lines as one file in which every line counts as changed.</summary>
    private static Task<IReadOnlyList<Finding>> AnalyzeAsync(params string[] lines)
    {
        var reviewer = new RoslynReviewer([new EmptyCatchAnalyzer()], NullLogger<RoslynReviewer>.Instance);
        var file = new SourceFile(
            "Demo.cs", string.Join("\n", lines), Enumerable.Range(1, lines.Length).ToHashSet());
        return reviewer.AnalyzeAsync([file]);
    }

    [Fact]
    public async Task Reports_an_empty_catch_on_the_catch_line()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); }",
            "        catch (Exception) { }",
            "    }",
            "    void Save() { }",
            "}");

        var finding = Assert.Single(findings);
        Assert.Equal(7, finding.Line);
        Assert.Equal(EmptyCatchAnalyzer.RuleId, finding.RuleId);
    }

    [Fact]
    public async Task Reports_a_catch_without_an_exception_type()
    {
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); }",
            "        catch",
            "        {",
            "        }",
            "    }",
            "    void Save() { }",
            "}");

        Assert.Equal(6, Assert.Single(findings).Line);
    }

    [Fact]
    public async Task Ignores_a_catch_that_handles_the_exception()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); }",
            "        catch (Exception ex) { Console.WriteLine(ex); }",
            "    }",
            "    void Save() { }",
            "}");

        Assert.Empty(findings);
    }

    [Fact]
    public async Task Ignores_a_catch_with_a_comment_on_the_same_line()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); }",
            "        catch (Exception) { /* the cache is optional */ }",
            "    }",
            "    void Save() { }",
            "}");

        Assert.Empty(findings);
    }

    [Fact]
    public async Task Ignores_a_catch_with_a_comment_on_its_own_line()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); }",
            "        catch (Exception)",
            "        {",
            "            // The cache is optional, so a failure here is fine.",
            "        }",
            "    }",
            "    void Save() { }",
            "}");

        Assert.Empty(findings);
    }

    [Fact]
    public async Task Reports_each_empty_catch()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Save(); } catch (Exception) { }",
            "        try { Save(); } catch (InvalidOperationException) { }",
            "    }",
            "    void Save() { }",
            "}");

        Assert.Equal(new[] { 6, 7 }, findings.Select(f => f.Line));
    }

    [Theory]
    [InlineData("OperationCanceledException", false)]
    [InlineData("TaskCanceledException", false)]
    [InlineData("System.OperationCanceledException ex", false)]
    [InlineData("Exception", true)]
    [InlineData("TimeoutException", true)]
    public async Task Ignoring_a_cancellation_is_fine_but_nothing_else_is(string caught, bool reported)
    {
        // Stopping work on purpose throws this exception, and there is nothing to handle.
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    async Task Stop(CancellationTokenSource source, Task work)",
            "    {",
            "        source.Cancel();",
            "        try { await work; }",
            $"        catch ({caught}) {{ }}",
            "    }",
            "}");

        Assert.Equal(reported, findings.Count == 1);
    }

    [Fact]
    public async Task Works_when_types_are_unknown()
    {
        // OrderService and PaymentException aren't in the file: like a real PR with one changed file.
        var findings = await AnalyzeAsync(
            "class Checkout",
            "{",
            "    void Pay()",
            "    {",
            "        try { new OrderService().Pay(); }",
            "        catch (PaymentException) { }",
            "    }",
            "}");

        Assert.Equal(6, Assert.Single(findings).Line);
    }
}
