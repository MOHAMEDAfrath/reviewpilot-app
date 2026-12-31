using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.GitHub;
using ReviewPilot.Api.Reviews;
using ReviewPilot.Api.SignIn;
using ReviewPilot.Api.Webhooks;

var builder = WebApplication.CreateBuilder(args);

// ValidateOnStart: refuse to start if a secret or setting is missing.
builder.Services.AddOptions<WebhookOptions>()
    .BindConfiguration("GitHub")
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<GitHubAppOptions>()
    .BindConfiguration("GitHub")
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<GeminiOptions>()
    .BindConfiguration("Gemini")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<ReviewLimitOptions>()
    .BindConfiguration("ReviewLimits")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<DatabaseOptions>()
    .BindConfiguration("ConnectionStrings")
    .ValidateDataAnnotations()
    .ValidateOnStart();

// A factory, not a scoped DbContext: the worker is a singleton, so it creates a short-lived
// context per review.
builder.Services.AddDbContextFactory<ReviewPilotDb>((services, options) =>
    ReviewPilotDb.Configure(options, services.GetRequiredService<IOptions<DatabaseOptions>>().Value.ReviewPilot));

builder.Services.AddGitHubSignIn();

// The OpenAI library, pointed at Gemini's OpenAI-compatible endpoint.
builder.Services.AddSingleton<IChatClient>(services =>
{
    var gemini = services.GetRequiredService<IOptions<GeminiOptions>>().Value;
    return new ChatClient(
        gemini.Model,
        new ApiKeyCredential(gemini.ApiKey),
        new OpenAIClientOptions
        {
            Endpoint = new Uri(gemini.Endpoint),
            NetworkTimeout = TimeSpan.FromSeconds(90),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0) // Polly retries instead, and logs it
        }).AsIChatClient();
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<GitHubAppAuth>();
builder.Services.AddSingleton<IPullRequestDiffs, OctokitPullRequestDiffs>();
builder.Services.AddSingleton<IPullRequestSourceFiles, OctokitPullRequestSourceFiles>();
builder.Services.AddSingleton<IPullRequestChanges, OctokitPullRequestChanges>();
builder.Services.AddSingleton<IRoslynReviewer>(services =>
    RoslynReviewer.CreateDefault(services.GetRequiredService<ILogger<RoslynReviewer>>()));
builder.Services.AddSingleton<IPullRequestReviewer, GeminiReviewer>();
builder.Services.AddSingleton<IPullRequestReviews, OctokitPullRequestReviews>();
builder.Services.AddSingleton<IReviewStore, ReviewStore>();
builder.Services.AddSingleton<IPullRequestHandler, PullRequestHandler>();
builder.Services.AddSingleton<ReviewQueue>();
builder.Services.AddHostedService<ReviewWorker>();

builder.Services.AddHttpClient<IWebhookDeliveries, GitHubWebhookDeliveries>((services, http) =>
{
    http.BaseAddress = new Uri(services.GetRequiredService<IOptions<GitHubAppOptions>>().Value.ApiUrl);
    http.DefaultRequestHeaders.Add("User-Agent", "ReviewPilot"); // GitHub refuses requests without one
    http.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
    http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2026-03-10");
});
// Not on a laptop: it uses the same GitHub App, so it would trigger real webhooks to the live site.
if (!builder.Environment.IsDevelopment())
    builder.Services.AddHostedService<MissedDeliveryChecker>();

var app = builder.Build();

app.UseGitHubSignIn();

// The version is the short commit number, to see when a deploy is live. Render sets the variable.
var version = app.Configuration["RENDER_GIT_COMMIT"] is { Length: >= 7 } commit ? commit[..7] : "local";
app.MapGet("/health", () => Results.Ok(new { status = "ok", version }));
app.MapGitHubWebhook();
app.MapReviewApi();
app.MapSignIn();

app.Run();
