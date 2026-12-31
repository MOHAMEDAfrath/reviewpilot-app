using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace ReviewPilot.Tests;

public class WebhookEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // GitHub's documented signature for this body and ApiFactory.WebhookSecret.
    private const string Body = "Hello, World!";
    private const string ValidSignature =
        "sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17";

    [Fact]
    public async Task Valid_signature_returns_202()
    {
        Assert.Equal(HttpStatusCode.Accepted, await PostAsync(Body, ValidSignature));
    }

    [Fact]
    public async Task Changed_body_returns_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync("Hello, World?", ValidSignature));
    }

    [Fact]
    public async Task Missing_signature_returns_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(Body, signature: null));
    }

    [Fact]
    public void App_does_not_start_without_a_secret()
    {
        using var noSecret = factory.WithWebHostBuilder(
            builder => builder.UseSetting("GitHub:WebhookSecret", ""));

        Assert.Throws<OptionsValidationException>(() => noSecret.CreateClient());
    }

    private async Task<HttpStatusCode> PostAsync(string body, string? signature)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/github")
        {
            Content = new StringContent(body)
        };
        if (signature is not null)
            request.Headers.Add("X-Hub-Signature-256", signature);

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
