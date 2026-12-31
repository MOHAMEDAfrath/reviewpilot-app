using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

public class GitHubAppAuthTests
{
    [Fact]
    public async Task App_jwt_meets_GitHubs_rules()
    {
        using var rsa = RSA.Create(2048); // throwaway key, made fresh for each run
        var auth = new GitHubAppAuth(
            Options.Create(new GitHubAppOptions
            {
                ClientId = "test-client-id",
                PrivateKey = rsa.ExportRSAPrivateKeyPem()
            }),
            TimeProvider.System);

        var jwt = auth.CreateAppJwt();

        // Check it the way GitHub does: with the public half of the key.
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(jwt, new TokenValidationParameters
        {
            ValidIssuer = "test-client-id",
            ValidateAudience = false,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKey = new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false))
        });
        Assert.True(result.IsValid, result.Exception?.Message);

        var token = new JsonWebToken(jwt);
        Assert.True(token.IssuedAt < DateTime.UtcNow);
        Assert.True(token.ValidTo - token.IssuedAt <= TimeSpan.FromMinutes(10));
    }
}
