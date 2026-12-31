using System.Threading.Channels;

namespace ReviewPilot.Api.Reviews;

/// <summary>What the background worker needs to know about a pull request event.</summary>
/// <param name="HeadSha">The commit the PR points to when the event was sent.
/// Unlike the branch name, it never moves, so files fetched by it match the diff.</param>
/// <param name="Before">After a push: the commit the PR pointed to before it. Otherwise null.</param>
public sealed record PullRequestJob(
    long InstallationId, string Owner, string Repo, int Number, string Action, string HeadSha,
    string? Before = null);

/// <summary>In-memory queue: waiting jobs are lost if the app restarts.</summary>
public sealed class ReviewQueue
{
    private readonly Channel<PullRequestJob> _channel =
        Channel.CreateBounded<PullRequestJob>(100);

    public int Count => _channel.Reader.Count;

    /// <summary>Returns false if the queue is full.</summary>
    public bool TryAdd(PullRequestJob job) => _channel.Writer.TryWrite(job);

    public IAsyncEnumerable<PullRequestJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
