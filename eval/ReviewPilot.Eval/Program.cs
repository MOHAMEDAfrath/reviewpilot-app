// Runs every case in eval/cases through Roslyn + one Gemini call and prints a scorecard.
//   dotnet run --project eval/ReviewPilot.Eval [--model <name>] [--case <name>] [--delay <seconds>]
// Cases are made-up public code: free-tier prompts may be used by Google.

using System.ClientModel;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenAI;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Eval;

// An explicit Main, not top-level statements: those create a public class named Program,
// which would clash with the API's Program in the test project.
public static class EvalRunner
{
    public static async Task Main(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile(RepoPaths.ApiSettings)
            .AddUserSecrets<CountingChatClient>()
            .AddCommandLine(args, new Dictionary<string, string>
            {
                ["--model"] = "Gemini:Model",
                ["--case"] = "Eval:Case",
                ["--delay"] = "Eval:DelaySeconds",
            })
            .Build();

        var gemini = new GeminiOptions
        {
            Model = config["Gemini:Model"] ?? throw new InvalidOperationException("Gemini:Model is not set."),
            Endpoint = config["Gemini:Endpoint"] ?? throw new InvalidOperationException("Gemini:Endpoint is not set."),
            ApiKey = config["Gemini:ApiKey"] ?? throw new InvalidOperationException("Gemini:ApiKey is not in user-secrets."),
        };
        var delay = TimeSpan.FromSeconds(double.Parse(config["Eval:DelaySeconds"] ?? "4"));

        var counting = new CountingChatClient(new OpenAI.Chat.ChatClient(
                gemini.Model,
                new ApiKeyCredential(gemini.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(gemini.Endpoint), NetworkTimeout = TimeSpan.FromSeconds(90) })
            .AsIChatClient());
        var reviewer = new GeminiReviewer(counting, Options.Create(gemini), NullLogger<GeminiReviewer>.Instance);
        var roslyn = RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);

        var cases = EvalCase.LoadAll()
            .Where(c => config["Eval:Case"] is not { } only || c.Name == only)
            .ToList();

        var promptVersion = ReviewPrompt.Version;
        Console.WriteLine($"Model {gemini.Model} · prompt {promptVersion} · {cases.Count} cases\n");
        Console.WriteLine($"{"case",-28} {"found",6} {"covered",8} {"fixes",6} {"offered",8} {"concise",8} {"tokens",8} {"s",5}");

        var rows = new List<object>();
        var problems = new List<string>();
        foreach (var evalCase in cases)
        {
            if (rows.Count > 0)
                await Task.Delay(delay); // stay under the free tier's requests-per-minute limit

            var file = evalCase.ToSourceFile();
            var findings = await roslyn.AnalyzeAsync([file]);
            var found = EvalScorer.Found(evalCase.Expected, findings);

            counting.Reset();
            ReviewResult review;
            try
            {
                review = (await reviewer.ReviewAsync(evalCase.Diff, findings)).Result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{evalCase.Name,-28} {found,6}   Gemini failed: {ex.Message}");
                problems.Add($"{evalCase.Name}: Gemini failed: {ex.Message}");
                rows.Add(new { evalCase.Name, Error = ex.Message });
                continue;
            }

            var covered = EvalScorer.Covered(findings, review);
            var fixes = await EvalScorer.FixesAsync(file, review, roslyn);
            var offered = evalCase.ExampleFix is null
                ? new CheckResult(0, 0, [])
                : EvalScorer.Offered(evalCase.Expected, await SuggestionChecker.RemoveBrokenAsync(review, [file], roslyn));
            var concise = EvalScorer.Concise(review, findings);
            var tokens = counting.InputTokens + counting.OutputTokens;

            Console.WriteLine(
                $"{evalCase.Name,-28} {found,6} {covered,8} {fixes,6} {offered,8} {concise,8} {tokens,8} {counting.Seconds,5:F1}");
            problems.AddRange(new[] { found, covered, fixes, offered, concise }
                .SelectMany(check => check.Problems)
                .Select(p => $"{evalCase.Name}: {p}"));
            rows.Add(new
            {
                evalCase.Name,
                Found = found,
                Covered = covered,
                Fixes = fixes,
                Offered = offered,
                Concise = concise,
                counting.InputTokens,
                counting.OutputTokens,
                counting.Seconds,
                Review = review,
            });
        }

        if (problems.Count > 0)
            Console.WriteLine("\nProblems:\n" + string.Join("\n", problems.Select(p => "  - " + p)));

        Directory.CreateDirectory(RepoPaths.Results);
        var resultPath = Path.Combine(RepoPaths.Results, $"{DateTime.Now:yyyyMMdd-HHmmss}-{gemini.Model}.json");
        File.WriteAllText(resultPath, JsonSerializer.Serialize(
            new { gemini.Model, PromptVersion = promptVersion, Cases = rows },
            new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }));
        Console.WriteLine($"\nSaved {resultPath}");
    }
}
