using System.Net.Http.Headers;
using System.Text.Json;

namespace ReviewPilot.Api.GitHub;

public interface IWebhookDeliveries
{
    /// <summary>Lists GitHub's attempts to send us webhooks since the given time, newest first.</summary>
    Task<IReadOnlyList<WebhookDelivery>> ListAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Asks GitHub to send one delivery again. It arrives later as a normal webhook.</summary>
    Task ResendAsync(long id, CancellationToken cancellationToken);
}

/// <summary>Calls GitHub over HTTP, because Octokit has no methods for webhook deliveries.</summary>
public sealed class GitHubWebhookDeliveries(HttpClient http, GitHubAppAuth auth) : IWebhookDeliveries
{
    private const int MaxPages = 10; // 100 deliveries each

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<IReadOnlyList<WebhookDelivery>> ListAsync(
        DateTimeOffset since, CancellationToken cancellationToken)
    {
        var deliveries = new List<WebhookDelivery>();
        var url = "app/hook/deliveries?per_page=100";

        for (var page = 0; page < MaxPages && url is not null; page++)
        {
            using var response = await SendAsync(HttpMethod.Get, url, cancellationToken);
            var items = await response.Content.ReadFromJsonAsync<List<WebhookDelivery>>(Json, cancellationToken) ?? [];
            deliveries.AddRange(items.Where(d => d.DeliveredAt >= since));

            // Newest first: once a page reaches older deliveries, the next pages are older still.
            url = items.Any(d => d.DeliveredAt < since) ? null : NextPage(response);
        }

        return deliveries;
    }

    public async Task ResendAsync(long id, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            HttpMethod.Post, $"app/hook/deliveries/{id}/attempts", cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        // These endpoints belong to the app itself, so they take the app's JWT, not an installation token.
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.CreateAppJwt());

        var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return response;
    }

    /// <summary>GitHub puts the next page's address in a header: Link: &lt;https://...&gt;; rel="next"</summary>
    private static string? NextPage(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Link", out var values)
            ? values.SelectMany(v => v.Split(','))
                .Where(link => link.Contains("rel=\"next\""))
                .Select(link => link.Split(';')[0].Trim(' ', '<', '>'))
                .FirstOrDefault()
            : null;
}
