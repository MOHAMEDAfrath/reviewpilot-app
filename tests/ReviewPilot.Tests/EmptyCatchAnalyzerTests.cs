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

    [Theory]
    // Specific: the code below the catch is the backup plan.
    [InlineData("catch (OverflowException)", false)]
    [InlineData("catch (System.OverflowException)", false)]
    [InlineData("catch (UnknownException)", false)]
    [InlineData("catch (Exception ex) when (ex is JsonException)", false)]
    [InlineData("catch (Exception ex) when (ex is JsonException or NotSupportedException)", false)]
    [InlineData("catch (Exception ex) when (ex is JsonException || ex is System.FormatException)", false)]
    // Catches everything, so it also hides the errors nobody thought of.
    [InlineData("catch", true)]
    [InlineData("catch (Exception)", true)]
    [InlineData("catch (System.Exception)", true)]
    [InlineData("catch (Exception ex) when (ex is not JsonException)", true)]
    [InlineData("catch (Exception ex) when (ex is JsonException or Exception)", true)]
    [InlineData("catch (Exception ex) when (retry)", true)]
    public async Task A_fallback_after_the_catch_is_fine_only_for_named_exceptions(string catchLine, bool reported)
    {
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    decimal Read(string text, bool retry)",
            "    {",
            "        try { return Convert.ToDecimal(text); }",
            $"        {catchLine} {{ }}",
            "        return decimal.Parse(text);",
            "    }",
            "}");

        Assert.Equal(reported, findings.Count == 1);
    }

    [Theory]
    [InlineData("return Load();", false)]
    [InlineData("var text = Load(); if (text != null) return text;", false)]
    [InlineData("using (Open()) { return Load(); }", false)]
    // The code below the catch also runs after a success, so it isn't a backup plan.
    [InlineData("Save();", true)]
    [InlineData("if (cached) return Load(); Save();", true)]
    [InlineData("Func<string> load = () => { return Load(); };", true)]
    public async Task A_fallback_needs_a_try_that_returns_the_value(string tryCode, bool reported)
    {
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    string Run(bool cached)",
            "    {",
            $"        try {{ {tryCode} }}",
            "        catch (IOException) { }",
            "        return \"saved\";",
            "    }",
            "}");

        Assert.Equal(reported, findings.Count == 1);
    }

    [Fact]
    public async Task Reports_an_empty_catch_with_nothing_after_it()
    {
        // The loop tries the next path, and nobody learns that this one failed.
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    string Run(string[] paths)",
            "    {",
            "        foreach (var path in paths)",
            "        {",
            "            try { return File.ReadAllText(path); }",
            "            catch (IOException) { }",
            "        }",
            "        return \"\";",
            "    }",
            "}");

        Assert.Equal(8, Assert.Single(findings).Line);
    }

    [Theory]
    [InlineData("File.Delete(path);", "IOException", "RP0014")]
    [InlineData("System.IO.File.Delete(path);", "System.IO.IOException", "RP0014")]
    [InlineData("if (Directory.Exists(path)) Directory.Delete(path, true);", "UnauthorizedAccessException", "RP0014")]
    // Anything else that can go wrong stays serious.
    [InlineData("File.Delete(path);", "Exception", "RP0001")]
    [InlineData("File.Delete(path); Save();", "IOException", "RP0001")]
    [InlineData("File.WriteAllText(path, \"\");", "IOException", "RP0001")]
    [InlineData("orders.Delete(path);", "IOException", "RP0001")]
    [InlineData("", "IOException", "RP0001")]
    public async Task Only_deleting_a_file_is_less_serious(string tryCode, string caught, string ruleId)
    {
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    void Run(string path)",
            "    {",
            $"        try {{ {tryCode} }}",
            $"        catch ({caught}) {{ }}",
            "    }",
            "}");

        Assert.Equal(ruleId, Assert.Single(findings).RuleId);
    }
}
