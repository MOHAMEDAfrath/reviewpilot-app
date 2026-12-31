using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class WebhookQueueTests
{
    private const string OpenedEvent = """
        {
          "action": "opened",
          "number": 42,
          "installation": { "id": 987 },
          "repository": { "name": "test-repo", "private": false, "owner": { "login": "octocat" } },
          "pull_request": { "head": { "sha": "abc123" } }
        }
        """;

    [Fact]
    public async Task Pull_request_event_is_queued()
    {
        using var factory = new ApiFactory();

        Assert.Equal(HttpStatusCode.Accepted, await PostAsync(factory, "pull_request", OpenedEvent));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var queue = factory.Services.GetRequiredService<ReviewQueue>();
        await foreach (var job in queue.ReadAllAsync(timeout.Token))
        {
            Assert.Equal(new PullRequestJob(987, "octocat", "test-repo", 42, "opened", "abc123"), job);
            break;
        }
    }

    [Theory]
    [InlineData("\"private\": true, ")]
    [InlineData("")] // not stated: treat as private
    public async Task Private_repository_is_not_queued(string privateField)
    {
        using var factory = new ApiFactory();
        var body = OpenedEvent.Replace("\"private\": false, ", privateField);

        Assert.Equal(HttpStatusCode.Accepted, await PostAsync(factory, "pull_request", body));

        Assert.Equal(0, factory.Services.GetRequiredService<ReviewQueue>().Count);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    public async Task Unusable_pull_request_event_returns_400(string body)
    {
        using var factory = new ApiFactory();

        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(factory, "pull_request", body));
    }

    [Fact]
    public async Task Pull_request_event_without_a_head_commit_returns_400()
    {
        using var factory = new ApiFactory();
        var body = OpenedEvent.Replace("\"sha\": \"abc123\"", "\"sha\": null");

        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(factory, "pull_request", body));
    }

    [Fact]
    public async Task Other_events_are_accepted_without_being_parsed()
    {
        using var factory = new ApiFactory();

        Assert.Equal(HttpStatusCode.Accepted, await PostAsync(factory, "ping", "{}"));
    }

    private static async Task<HttpStatusCode> PostAsync(ApiFactory factory, string eventName, string body)
    {
        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(ApiFactory.WebhookSecret), Encoding.UTF8.GetBytes(body));

        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/github")
        {
            Content = new StringContent(body)
        };
        request.Headers.Add("X-GitHub-Event", eventName);
        request.Headers.Add("X-Hub-Signature-256", "sha256=" + Convert.ToHexStringLower(hash));

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
