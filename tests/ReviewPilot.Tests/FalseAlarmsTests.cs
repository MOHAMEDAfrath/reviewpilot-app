using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

/// <summary>Both patterns come from real projects. The "still reported" tests keep real bugs visible.</summary>
public class FalseAlarmsTests
{
    private static readonly RoslynReviewer Reviewer =
        RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);

    private static async Task<bool> IsReportedAsync(string ruleId, string members)
    {
        var text = $"class Demo\n{{\n{members}\n}}";
        var file = new SourceFile("Demo.cs", text, Enumerable.Range(1, text.Split('\n').Length).ToHashSet());
        return (await Reviewer.AnalyzeAsync([file])).Any(f => f.RuleId == ruleId);
    }

    [Theory]
    [InlineData("factory.CreateClient()")]
    [InlineData("factory.CreateClient(\"github\")")]
    public async Task A_client_from_the_factory_does_not_have_to_be_disposed(string create)
    {
        Assert.False(await IsReportedAsync("CA2000", $$"""
            async Task<string> M(IHttpClientFactory factory)
            {
                var http = {{create}};
                return await http.GetStringAsync("https://example.com");
            }
            """));
    }

    [Theory]
    [InlineData("new HttpClient()")]
    [InlineData("CreateClient()")] // the same name, but not the factory's method
    public async Task Any_other_client_is_still_reported(string create)
    {
        Assert.True(await IsReportedAsync("CA2000", $$"""
            string M()
            {
                var http = {{create}};
                return http.ToString();
            }
            static HttpClient CreateClient() => new HttpClient();
            """));
    }

    /// <summary>The code after two tasks that use the same disposable object.</summary>
    private static Task<bool> TaskIsReportedAsync(string rest) => IsReportedAsync("CA2025", $$"""
        async Task<int> M(bool stop)
        {
            using var s = new MemoryStream();
            var a = N(s);
            var b = N(s);
            {{rest}}
        }
        async Task<int> N(Stream s) { await Task.Yield(); return s.ReadByte(); }
        """);

    [Theory]
    [InlineData("await Task.WhenAll(a, b); return 1;")]
    [InlineData("await Task.WhenAll(a, b).ConfigureAwait(false); return 1;")]
    [InlineData("var both = await Task.WhenAll(a, b); return both[0];")]
    [InlineData("Console.WriteLine(); await Task.WhenAll(a, b); return 1;")]
    public async Task Tasks_awaited_before_the_object_is_disposed_are_fine(string rest)
    {
        Assert.False(await TaskIsReportedAsync(rest));
    }

    [Theory]
    [InlineData("return 1;")]                                                     // nobody waits
    [InlineData("await Task.WhenAny(a, b); return 1;")]                           // waits for only one
    [InlineData("if (stop) return 0; await Task.WhenAll(a, b); return 1;")]       // can leave early
    [InlineData("s.Dispose(); await Task.WhenAll(a, b); return 1;")]              // disposed too early
    [InlineData("await a; return await b;")]                                      // if a fails, b is still running
    [InlineData("if (stop) { await Task.WhenAll(a, b); } return 1;")]             // waits only sometimes
    public async Task Tasks_that_may_still_run_are_reported(string rest)
    {
        Assert.True(await TaskIsReportedAsync(rest));
    }

    [Fact]
    public async Task Tasks_started_in_a_lambda_and_awaited_are_fine()
    {
        // As in the real project: the call is inside a lambda, and the task is awaited outside it.
        Assert.False(await IsReportedAsync("CA2025", """
            async Task M(IHttpClientFactory factory)
            {
                using var client = factory.CreateClient("data");
                var a = TryAsync(() => LoadAsync(client, "a"));
                var b = TryAsync(() => LoadAsync(client, "b"));
                await Task.WhenAll(a, b);
            }
            static async Task<string> LoadAsync(HttpClient client, string path) => await client.GetStringAsync(path);
            static async Task<string> TryAsync(Func<Task<string>> load) => await load();
            """));
    }
}
