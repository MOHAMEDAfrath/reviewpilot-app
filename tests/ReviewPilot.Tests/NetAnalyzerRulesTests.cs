using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

/// <summary>
/// Proves each CA rule we picked still works when Roslyn only sees one changed file.
/// </summary>
public class NetAnalyzerRulesTests
{
    private static readonly RoslynReviewer Reviewer =
        RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);

    /// <summary>Analyzes the lines as one file in which every line counts as changed.</summary>
    private static async Task<(string RuleId, int Line)[]> AnalyzeAsync(params string[] lines)
    {
        var file = new SourceFile(
            "Demo.cs", string.Join("\n", lines), Enumerable.Range(1, lines.Length).ToHashSet());
        var findings = await Reviewer.AnalyzeAsync([file]);
        return findings.Select(f => (f.RuleId, f.Line)).ToArray();
    }

    [Fact]
    public async Task CA2200_reports_a_rethrow_that_loses_the_stack_trace()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "void Run()",
            "{",
            "try{ Save(); }",
            "    catch (Exception ex)",
            "    {",
            "        throw ex;",
            "    }",
            "}",
            "void Save()",
            "}");

        Assert.Contains(("CA2200", 9), findings);
    }

    [Fact]
    public async Task CA2016_reports_a_cancellation_token_that_is_not_forwarded()
    {
        var findings = await AnalyzeAsync(
            "using System.Threading;",
            "using System.Threading.Tasks;",
            "class Demo",
            "{",
            "    async Task Run(CancellationToken cancellationToken)",
            "    {",
            "        await Task.Delay(1000);",
            "    }",
            "}");

        Assert.Contains(("CA2016", 7), findings);
    }

    [Fact]
    public async Task CA1806_reports_an_ignored_string_result()
    {
        // Strings never change, so Trim() on its own does nothing.
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    void Run(string name)",
            "    {",
            "        name.Trim();",
            "    }",
            "}");

        Assert.Contains(("CA1806", 5), findings);
    }

    [Fact]
    public async Task CA2201_reports_throwing_the_base_exception_type()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        throw new Exception(\"Something failed\");",
            "    }",
            "}");

        Assert.Contains(("CA2201", 6), findings);
    }

    [Fact]
    public async Task CA2208_reports_a_parameter_name_that_does_not_exist()
    {
        var findings = await AnalyzeAsync(
            "using System;",
            "class Demo",
            "{",
            "    void Run(string name)",
            "    {",
            "        if (name is null) throw new ArgumentNullException(\"nmae\");",
            "    }",
            "}");

        Assert.Contains(("CA2208", 6), findings);
    }

    [Fact]
    public async Task CA1849_reports_a_blocking_call_in_an_async_method()
    {
        var findings = await AnalyzeAsync(
            "using System.IO;",
            "using System.Threading.Tasks;",
            "class Demo",
            "{",
            "    async Task<string> Run(string path)",
            "    {",
            "        await Task.Yield();",
            "        return File.ReadAllText(path);",
            "    }",
            "}");

        Assert.Contains(("CA1849", 8), findings);
    }

    [Fact]
    public async Task CA1854_reports_ContainsKey_followed_by_the_indexer()
    {
        var findings = await AnalyzeAsync(
            "using System.Collections.Generic;",
            "class Demo",
            "{",
            "    int Run(Dictionary<string, int> stock)",
            "    {",
            "        if (stock.ContainsKey(\"apple\")) return stock[\"apple\"];",
            "        return 0;",
            "    }",
            "}");

        Assert.Contains(("CA1854", 6), findings);
    }

    [Fact]
    public async Task CA2017_reports_a_logging_template_with_missing_arguments()
    {
        var findings = await AnalyzeAsync(
            "using Microsoft.Extensions.Logging;",
            "class Demo",
            "{",
            "    void Run(ILogger logger)",
            "    {",
            "        logger.LogInformation(\"Order {Id} for {Customer}\", 42);",
            "    }",
            "}");

        Assert.Contains(("CA2017", 6), findings);
    }

    [Fact]
    public async Task CA2254_reports_an_interpolated_logging_template()
    {
        var findings = await AnalyzeAsync(
            "using Microsoft.Extensions.Logging;",
            "class Demo",
            "{",
            "    void Run(ILogger logger, int id)",
            "    {",
            "        logger.LogInformation($\"Order {id} saved\");",
            "    }",
            "}");

        Assert.Contains(("CA2254", 6), findings);
    }

    /// <summary>Each rule finds its bug, and nothing else complains about the same code.</summary>
    [Theory]
    [InlineData("CA2012", "ValueTask<int> Load() => new(1); async Task<int> Run() { var load = Load(); return await load + await load; }")]
    [InlineData("CA2013", "bool Run(int a, int b) => ReferenceEquals(a, b);")]
    [InlineData("CA2014", "void Run() { for (var i = 0; i < 9; i++) { Span<int> s = stackalloc int[9]; s[0] = i; } }")]
    [InlineData("CA2021", "object Run(List<int> ids) => ids.Cast<string>().ToList();")]
    [InlineData("CA2022", "void Run(Stream stream, byte[] buffer) { stream.Read(buffer, 0, buffer.Length); }")]
    [InlineData("CA2219", "void Run() { try { Run(); } finally { throw new InvalidOperationException(); } }")]
    [InlineData("CA2241", "string Run(int id) => string.Format(\"{0} {1}\", id);")]
    [InlineData("CA2242", "bool Run(double price) => price == double.NaN;")]
    [InlineData("CA2245", "int Price { get; set; } void Run(int price) { Price = Price; }")]
    [InlineData("CA2247", "object Run() => new TaskCompletionSource(TaskContinuationOptions.RunContinuationsAsynchronously);")]
    [InlineData("CA1001", "private readonly HttpClient _client = new(); void Run() => _client.CancelPendingRequests();")]
    [InlineData("CA1869", "string Run(int id) => JsonSerializer.Serialize(id, new JsonSerializerOptions { WriteIndented = true });")]
    [InlineData("CA2100", "void Run(DbCommand c, string name) { c.CommandText = \"SELECT * FROM Users WHERE Name = '\" + name + \"'\"; }")]
    [InlineData("CA5350", "object Run() => SHA1.Create();")]
    [InlineData("CA5351", "object Run() => MD5.Create();")]
    public async Task Reports_the_bug(string ruleId, string member)
    {
        var findings = await AnalyzeAsync(
            "using System; using System.Collections.Generic; using System.Data.Common; using System.IO; using System.Linq;",
            "using System.Net.Http; using System.Security.Cryptography; using System.Text.Json; using System.Threading.Tasks;",
            $"class Demo {{ {member} }}");

        Assert.Equal([ruleId], findings.Select(f => f.RuleId).Distinct());
    }

    [Fact]
    public async Task The_default_reviewer_still_runs_RP0001()
    {
        var findings = await AnalyzeAsync(
            "class Demo",
            "{",
            "    void Run()",
            "    {",
            "        try { Run(); } catch { }",
            "    }",
            "}");

        Assert.Contains((EmptyCatchAnalyzer.RuleId, 5), findings);
    }

    [Fact]
    public async Task Limitation_CA2016_is_missed_when_the_called_type_is_not_in_the_pr()
    {
        // OrderRepository lives in another file, so Roslyn can't see that SaveAsync
        // has an overload taking a CancellationToken. This test documents the gap.
        var findings = await AnalyzeAsync(
            "using System.Threading;",
            "using System.Threading.Tasks;",
            "class Demo",
            "{",
            "    private readonly OrderRepository _repository = null!;",
            "    async Task Run(CancellationToken cancellationToken)",
            "    {",
            "        await _repository.SaveAsync();",
            "    }",
            "}");

        Assert.DoesNotContain(findings, f => f.RuleId == "CA2016");
    }
}
