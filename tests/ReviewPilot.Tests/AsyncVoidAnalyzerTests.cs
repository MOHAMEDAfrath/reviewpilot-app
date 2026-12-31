using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class AsyncVoidAnalyzerTests
{
    /// <summary>Analyzes a class with this one method, on line 5, in which every line counts as changed.</summary>
    private static Task<IReadOnlyList<Finding>> AnalyzeAsync(string method)
    {
        var reviewer = new RoslynReviewer([new AsyncVoidAnalyzer()], NullLogger<RoslynReviewer>.Instance);
        string[] lines = ["using System;", "using System.Threading.Tasks;", "class Demo", "{", method, "}"];
        return reviewer.AnalyzeAsync(
            [new SourceFile("Demo.cs", string.Join("\n", lines), Enumerable.Range(1, lines.Length).ToHashSet())]);
    }

    [Theory]
    [InlineData("public async void Save() { await Task.Delay(1); }")]
    [InlineData("static async void Save(int id) => await Task.Delay(id);")]
    [InlineData("async void Save(string name, int id) { await Task.Delay(id); }")]
    public async Task Reports_an_async_void_method(string method)
    {
        var finding = Assert.Single(await AnalyzeAsync(method));

        Assert.Equal(AsyncVoidAnalyzer.RuleId, finding.RuleId);
        Assert.Equal(5, finding.Line);
        Assert.StartsWith("'Save' is async void", finding.Message);
    }

    [Theory]
    [InlineData("async Task Save() { await Task.Delay(1); }")]
    [InlineData("async Task<int> Save() { await Task.Delay(1); return 1; }")]
    [InlineData("void Save() { }")]
    public async Task Ignores_other_methods(string method)
    {
        Assert.Empty(await AnalyzeAsync(method));
    }

    [Theory]
    [InlineData("async void Save_Click(object sender, EventArgs e) { await Task.Delay(1); }")]
    [InlineData("async void Save_Click(object? sender, RoutedEventArgs e) { await Task.Delay(1); }")]
    public async Task Ignores_event_handlers(string method)
    {
        Assert.Empty(await AnalyzeAsync(method));
    }
}
