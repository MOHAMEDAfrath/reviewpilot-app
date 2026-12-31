using System.Text;
using ReviewPilot.Api.Webhooks;

namespace ReviewPilot.Tests;

public class WebhookSignatureTests
{
    // Public example values from GitHub's webhook documentation, not real secrets.
    private const string Secret = "It's a Secret to Everybody";
    private const string Hex = "757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17";
    private const string ValidHeader = "sha256=" + Hex;
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("Hello, World!");

    [Fact]
    public void Accepts_a_valid_signature()
    {
        Assert.True(WebhookSignature.IsValid(Body, ValidHeader, Secret));
    }

    [Fact]
    public void Rejects_a_changed_body()
    {
        var changedBody = Encoding.UTF8.GetBytes("Hello, World?");

        Assert.False(WebhookSignature.IsValid(changedBody, ValidHeader, Secret));
    }

    [Fact]
    public void Rejects_the_wrong_secret()
    {
        Assert.False(WebhookSignature.IsValid(Body, ValidHeader, "wrong-secret"));
    }

    [Theory]
    [InlineData(null)]                // header missing
    [InlineData("")]
    [InlineData(Hex)]                 // no "sha256=" prefix
    [InlineData("sha1=" + Hex)]       // wrong algorithm
    [InlineData("sha256=")]           // nothing after the prefix
    [InlineData("sha256=abc")]        // odd number of hex characters
    [InlineData("sha256=abcd")]       // valid hex, but too short
    [InlineData("sha256=not-hex!")]
    public void Rejects_a_missing_or_malformed_header(string? header)
    {
        Assert.False(WebhookSignature.IsValid(Body, header, Secret));
    }
}
