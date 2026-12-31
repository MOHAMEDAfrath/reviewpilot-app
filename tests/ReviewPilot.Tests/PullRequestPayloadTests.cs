using System.Text;
using ReviewPilot.Api.Reviews;
using ReviewPilot.Api.Webhooks;

namespace ReviewPilot.Tests;

public class PullRequestPayloadTests
{
    [Fact]
    public void Reads_the_commits_of_a_push()
    {
        var body = """
            {
              "action": "synchronize", "number": 42, "before": "old111", "after": "abc123",
              "installation": { "id": 987 },
              "repository": { "name": "test-repo", "private": false, "owner": { "login": "octocat" } },
              "pull_request": { "head": { "sha": "abc123" } }
            }
            """;

        var job = PullRequestPayload.Parse(Encoding.UTF8.GetBytes(body))?.ToJob();

        Assert.Equal(new PullRequestJob(987, "octocat", "test-repo", 42, "synchronize", "abc123", "old111"), job);
    }
}
