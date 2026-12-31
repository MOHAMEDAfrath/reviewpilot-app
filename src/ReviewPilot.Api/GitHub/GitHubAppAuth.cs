using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Octokit;

namespace ReviewPilot.Api.GitHub;

/// <summary>Proves to GitHub that we are the ReviewPilot app.</summary>
public sealed class GitHubAppAuth(IOptions<GitHubAppOptions> options, TimeProvider time)
{
    private static readonly ProductHeaderValue UserAgent = new("ReviewPilot");

    /// <summary>Step 1: a short-lived JWT that says "I am the app".</summary>
    public string CreateAppJwt()
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(options.Value.PrivateKey);

        var key = new RsaSecurityKey(rsa)
        {
            // The library would otherwise cache a signer that uses the disposed key.
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
        };

        var now = time.GetUtcNow().UtcDateTime;
        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false };

        return handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.ClientId,
            IssuedAt = now.AddSeconds(-60), // allows for clocks that differ slightly
            Expires = now.AddMinutes(9),    // GitHub's maximum is 10 minutes
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        });
    }

    /// <summary>Step 2: swap the JWT for a 1-hour token limited to one installation.</summary>
    public async Task<IGitHubClient> CreateInstallationClientAsync(long installationId)
    {
        var token = await CreateAppClient().GitHubApps.CreateInstallationToken(installationId);

        return new GitHubClient(UserAgent) { Credentials = new Credentials(token.Token) };
    }

    /// <summary>The name GitHub shows for what the app posts, for example "my-app[bot]".</summary>
    public async Task<string> GetBotLoginAsync() =>
        (await CreateAppClient().GitHubApps.GetCurrent()).Slug + "[bot]";

    private GitHubClient CreateAppClient() =>
        new(UserAgent) { Credentials = new Credentials(CreateAppJwt(), AuthenticationType.Bearer) };
}
