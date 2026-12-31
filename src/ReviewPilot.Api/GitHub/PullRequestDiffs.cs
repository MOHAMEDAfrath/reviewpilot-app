using System.Text;
using Microsoft.Extensions.Options;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.GitHub;

public interface IPullRequestDiffs
{
    /// <summary>Returns the changed files and their diffs as one text, cut if very large.</summary>
    Task<string> GetAsync(PullRequestJob job);
}

public sealed class OctokitPullRequestDiffs(GitHubAppAuth auth, IOptions<GeminiOptions> options)
    : IPullRequestDiffs
{
    public async Task<string> GetAsync(PullRequestJob job)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        var files = await client.PullRequest.Files(job.Owner, job.Repo, job.Number);

        return DiffText.Build(
            files.Select(f => new ChangedFile(f.FileName, f.Status, f.Patch)),
            options.Value.MaxDiffChars);
    }
}

public sealed record ChangedFile(string Name, string Status, string? Patch);

public static class DiffText
{
    public const string CutNotice = "\n[Diff cut here because it is too large]";

    public static string Build(IEnumerable<ChangedFile> files, int maxChars)
    {
        var text = new StringBuilder();
        foreach (var file in files)
        {
            text.Append($"File: {file.Name} ({file.Status})\n{Content(file)}\n\n");
        }

        return text.Length <= maxChars
            ? text.ToString()
            : text.ToString(0, maxChars) + CutNotice;
    }

    /// <summary>
    /// What Gemini may see of a file. Only C# is reviewed, so other files, such as settings files
    /// with passwords in them, are named but not sent.
    /// </summary>
    private static string Content(ChangedFile file)
    {
        if (!file.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            return "(not a C# file, so its content is not shown)";

        // GitHub sends no patch for binary or very large files.
        return file.Patch is null ? "(no text diff)" : SecretHider.Hide(file.Patch);
    }
}
