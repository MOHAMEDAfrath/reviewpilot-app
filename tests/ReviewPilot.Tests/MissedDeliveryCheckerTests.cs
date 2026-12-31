using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class MissedDeliveryCheckerTests
{
    private readonly Mock<IWebhookDeliveries> _deliveries = new();

    [Fact]
    public async Task Resends_only_what_was_missed_in_the_last_three_days()
    {
        SetUpList(Attempt(1, 504), Attempt(2, 202));

        await CheckAsync();

        _deliveries.Verify(d => d.ListAsync(
            It.Is<DateTimeOffset>(since => Math.Abs((DateTimeOffset.UtcNow.AddDays(-3) - since).TotalMinutes) < 1),
            It.IsAny<CancellationToken>()));
        _deliveries.Verify(d => d.ResendAsync(1, It.IsAny<CancellationToken>()), Times.Once);
        _deliveries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task One_refused_delivery_does_not_stop_the_others()
    {
        SetUpList(Attempt(1, 504), Attempt(2, 504));
        _deliveries.Setup(d => d.ResendAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("422"));

        await CheckAsync();

        _deliveries.Verify(d => d.ResendAsync(2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_GitHub_error_does_not_stop_the_app()
    {
        _deliveries.Setup(d => d.ListAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("GitHub is down"));

        await CheckAsync(); // must not throw
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)] // a laptop must not trigger real webhooks
    public void Runs_only_on_the_server(string environment, bool runs)
    {
        var found = false;
        using var factory = new ApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .ConfigureTestServices(services =>
            {
                var checker = services.SingleOrDefault(s => s.ImplementationType == typeof(MissedDeliveryChecker));
                found = checker is not null;
                if (checker is not null)
                    services.Remove(checker); // so the test never calls the real GitHub
            }));

        _ = app.Services.GetRequiredService<IWebhookDeliveries>(); // starts the app

        Assert.Equal(runs, found);
    }

    private Task CheckAsync() =>
        new MissedDeliveryChecker(_deliveries.Object, TimeProvider.System, NullLogger<MissedDeliveryChecker>.Instance)
            .CheckAsync(CancellationToken.None);

    private void SetUpList(params WebhookDelivery[] list) =>
        _deliveries.Setup(d => d.ListAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(list);

    private static WebhookDelivery Attempt(long id, int statusCode) =>
        new(id, $"guid-{id}", DateTimeOffset.UtcNow, statusCode, "pull_request", "opened");
}
