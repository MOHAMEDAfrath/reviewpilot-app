using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace ReviewPilot.Tests;

public class HealthEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Get_health_returns_200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("2b0d6edf00d2b0d6edf00d", "2b0d6ed")]
    [InlineData("", "local")] // not on Render
    public async Task Health_shows_which_version_is_running(string commit, string version)
    {
        using var client = factory
            .WithWebHostBuilder(builder => builder.UseSetting("RENDER_GIT_COMMIT", commit))
            .CreateClient();

        var health = await client.GetStringAsync("/health");

        Assert.Equal($$"""{"status":"ok","version":"{{version}}"}""", health);
    }
}
