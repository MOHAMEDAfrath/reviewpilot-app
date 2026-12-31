using Octokit;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.GitHub;

public interface IPullRequestChanges
{
    /// <summary>The commit the pull request points to now. It can be newer than the job's commit.</summary>
    Task<string> GetHeadShaAsync(PullRequestJob job);

    /// <summary>
    /// The lines changed between an earlier commit and the job's commit, by file path.
    /// Null if the history was rewritten (rebase or force push), so there is no clear "since".
    /// </summary>
    Task<IReadOnlyDictionary<string, IReadOnlySet<int>>?> GetChangedLinesAsync(PullRequestJob job, string sinceSha);
}

public static class CommitComparison
{
    /// <summary>
    /// Reads GitHub's answer to "compare these two commits". Pure, so it can be tested without GitHub.
    /// </summary>
    /// <param name="status">
    /// "ahead": only new commits were added. "identical": the same commit.
    /// "behind" or "diverged": commits we knew are gone from the branch.
    /// </param>
    public static IReadOnlyDictionary<string, IReadOnlySet<int>>? ChangedLines(
        string status, IEnumerable<ChangedFile> files) =>
        status is "ahead" or "identical"
            // GitHub sends no patch for binary or very large files.
            ? files.Where(f => f.Patch is not null).ToDictionary(f => f.Name, f => PatchLines.ChangedLines(f.Patch!))
            : null;
}

public sealed class OctokitPullRequestChanges(GitHubAppAuth auth) : IPullRequestChanges
{
    public async Task<string> GetHeadShaAsync(PullRequestJob job)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        var pullRequest = await client.PullRequest.Get(job.Owner, job.Repo, job.Number);
        return pullRequest.Head.Sha;
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlySet<int>>?> GetChangedLinesAsync(
        PullRequestJob job, string sinceSha)
    {
        var client = await auth.CreateInstallationClientAsync(job.InstallationId);
        return await CompareAsync(client, job, sinceSha);
    }

    /// <summary>Kept apart from the sign-in, so it can be tried with any GitHub client.</summary>
    public static async Task<IReadOnlyDictionary<string, IReadOnlySet<int>>?> CompareAsync(
        IGitHubClient client, PullRequestJob job, string sinceSha)
    {
        try
        {
            var result = await client.Repository.Commit.Compare(job.Owner, job.Repo, sinceSha, job.HeadSha);
            return CommitComparison.ChangedLines(
                result.Status, result.Files.Select(f => new ChangedFile(f.Filename, f.Status, f.Patch)));
        }
        catch (NotFoundException)
        {
            // GitHub has deleted the old commit: that only happens after the history was rewritten.
            return null;
        }
    }
}
