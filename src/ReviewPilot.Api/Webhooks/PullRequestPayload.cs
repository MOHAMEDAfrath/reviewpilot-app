using System.Text.Json;
using System.Text.Json.Serialization;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Api.Webhooks;

/// <summary>The few fields we use from GitHub's pull_request event.</summary>
public sealed record PullRequestPayload(
    string? Action,
    int Number,
    PullRequestPayload.InstallationInfo? Installation,
    PullRequestPayload.RepositoryInfo? Repository,
    // GitHub uses snake_case here; the Web options only map camelCase names.
    [property: JsonPropertyName("pull_request")] PullRequestPayload.PullRequestInfo? PullRequest,
    // Only sent for pushes ("synchronize").
    string? Before = null)
{
    public sealed record InstallationInfo(long Id);
    public sealed record RepositoryInfo(string? Name, OwnerInfo? Owner, bool? Private);
    public sealed record OwnerInfo(string? Login);
    public sealed record PullRequestInfo(HeadInfo? Head);
    public sealed record HeadInfo(string? Sha);

    /// <summary>False unless GitHub says the repository is public.</summary>
    public bool IsPublic => Repository?.Private is false;

    /// <summary>Returns null if the body isn't valid JSON.</summary>
    public static PullRequestPayload? Parse(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<PullRequestPayload>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Returns null if a field we need is missing.</summary>
    public PullRequestJob? ToJob() =>
        this is
        {
            Action: { } action,
            Number: > 0 and var number,
            Installation.Id: var installationId,
            Repository: { Name: { } repo, Owner.Login: { } owner },
            PullRequest.Head.Sha: { } headSha
        }
            ? new PullRequestJob(installationId, owner, repo, number, action, headSha, Before)
            : null;
}
