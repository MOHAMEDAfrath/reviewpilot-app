using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class WebhookDeliveriesTests
{
    private static readonly DateTimeOffset Since = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Reads_GitHubs_list_and_signs_in_as_the_app()
    {
        var gitHub = new FakeGitHub(Page("""
            [{"id":12,"guid":"aaa","delivered_at":"2026-12-29T10:00:00Z","redelivery":false,"duration":10.0,
              "status":"timed out","status_code":504,"event":"pull_request","action":"opened"},
             {"id":11,"guid":"bbb","delivered_at":"2026-12-29T09:00:00Z","redelivery":false,"duration":0.1,
              "status":"OK","status_code":200,"event":"push","action":null}]
            """));

        var list = await Client(gitHub).ListAsync(Since, default);

        Assert.Equal(
            [
                new WebhookDelivery(12, "aaa", new(2026, 12, 29, 10, 0, 0, TimeSpan.Zero), 504, "pull_request", "opened"),
                new WebhookDelivery(11, "bbb", new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero), 200, "push", null),
            ],
            list);
        Assert.Equal(["GET https://api.example/app/hook/deliveries?per_page=100 Bearer"], gitHub.Requests);
    }

    [Fact]
    public async Task Follows_the_next_page_until_deliveries_are_too_old()
    {
        const string next = "<https://api.example/app/hook/deliveries?per_page=100&cursor=v1_2>; rel=\"next\"";
        var gitHub = new FakeGitHub(
            Page(Item(3, "2026-12-29T10:00:00Z"), next),
            Page(Item(2, "2026-12-26T00:00:00Z") + Item(1, "2026-12-25T23:59:59Z"), next));

        var list = await Client(gitHub).ListAsync(Since, default);

        Assert.Equal([3L, 2L], list.Select(d => d.Id));
        Assert.Equal(2, gitHub.Requests.Count);
        Assert.Contains("cursor=v1_2", gitHub.Requests[1]);
    }

    [Fact]
    public async Task Resends_by_id()
    {
        var gitHub = new FakeGitHub(new HttpResponseMessage(HttpStatusCode.Accepted));

        await Client(gitHub).ResendAsync(12, default);

        Assert.Equal(["POST https://api.example/app/hook/deliveries/12/attempts Bearer"], gitHub.Requests);
    }

    [Fact]
    public async Task A_refusal_from_GitHub_is_an_error()
    {
        var gitHub = new FakeGitHub(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity));

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(gitHub).ResendAsync(12, default));
    }

    private static string Item(long id, string deliveredAt) =>
        $$"""{"id":{{id}},"guid":"g{{id}}","delivered_at":"{{deliveredAt}}","status_code":504,"event":"push","action":null}""";

    private static HttpResponseMessage Page(string json, string? link = null)
    {
        if (!json.StartsWith('['))
            json = $"[{json.Replace("}{", "},{")}]";
        var response = new HttpResponseMessage { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (link is not null)
            response.Headers.Add("Link", link);
        return response;
    }

    private static GitHubWebhookDeliveries Client(FakeGitHub gitHub)
    {
        using var rsa = RSA.Create(2048); // throwaway key
        var options = new GitHubAppOptions { ClientId = "test", PrivateKey = rsa.ExportRSAPrivateKeyPem() };
        return new GitHubWebhookDeliveries(
            new HttpClient(gitHub) { BaseAddress = new Uri("https://api.example/") },
            new GitHubAppAuth(Options.Create(options), TimeProvider.System));
    }

    /// <summary>Gives the prepared answers in order and remembers what was asked.</summary>
    private sealed class FakeGitHub(params HttpResponseMessage[] answers) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri} {request.Headers.Authorization?.Scheme}");
            return Task.FromResult(answers[Requests.Count - 1]);
        }
    }
}
