using System.Text;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.GitHub;

/// <summary>A changed C# file: its full new text and the lines the PR added.</summary>
public sealed record SourceFile(string Path, string Text, IReadOnlySet<int> ChangedLines);

public interface IPullRequestSourceFiles
{
    /// <summary>Returns the changed C# files as they are at the PR's head commit.</summary>
    Task<IReadOnlyList<SourceFile>> GetAsync(PullRequestJob job);
}

public static class SourceFileSelection
{
    /// <summary>
    /// Picks the files worth analysing, in the order given: C# files that still exist
    /// and have a text diff, at most <paramref name="maxFiles"/> of them.
    /// </summary>
    public static IReadOnlyList<ChangedFile> Select(IEnumerable<ChangedFile> files, int maxFiles)
    {
        return files.Where(x => x.Status != "removed" && x.Patch != null && x.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Take(maxFiles).ToList();
    }
}

public sealed class OctokitPullRequestSourceFiles(GitHubAppAuth auth) : IPullRequestSourceFiles
{
    /// <summary>Each file is one API call, so this also caps the work per PR.</summary>
    public const int MaxFiles = 20;

    public async Task<IReadOnlyList<SourceFile>> GetAsync(PullRequestJob job)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        var files = await client.PullRequest.Files(job.Owner, job.Repo, job.Number);
        var chosen = SourceFileSelection.Select(
            files.Select(f => new ChangedFile(f.FileName, f.Status, f.Patch)), MaxFiles);

        var result = new List<SourceFile>();
        foreach (var file in chosen)
        {
            // By SHA, not branch name: a new push can't change what we read.
            var bytes = await client.Repository.Content.GetRawContentByRef(
                job.Owner, job.Repo, file.Name, job.HeadSha);

            // Visual Studio often saves files with a byte order mark; drop it from the text.
            var text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');

            // Select only returns files that have a patch.
            result.Add(new SourceFile(file.Name, text, PatchLines.ChangedLines(file.Patch!)));
        }

        return result;
    }
}
