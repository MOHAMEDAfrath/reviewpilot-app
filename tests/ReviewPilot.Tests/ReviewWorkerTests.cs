using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class ReviewWorkerTests
{
    [Fact]
    public async Task Keeps_working_after_a_job_fails()
    {
        var bad = new PullRequestJob(987, "octocat", "test-repo", 1, "opened", "abc123");
        var good = bad with { Number = 2 };
        var goodJobHandled = new TaskCompletionSource();

        var handler = new Mock<IPullRequestHandler>();
        handler.Setup(h => h.HandleAsync(bad)).ThrowsAsync(new InvalidOperationException("boom"));
        handler.Setup(h => h.HandleAsync(good))
            .Callback(() => goodJobHandled.SetResult())
            .Returns(Task.CompletedTask);

        var queue = new ReviewQueue();
        queue.TryAdd(bad);
        queue.TryAdd(good);

        using var worker = new ReviewWorker(queue, handler.Object, NullLogger<ReviewWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await goodJobHandled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);
    }
}
