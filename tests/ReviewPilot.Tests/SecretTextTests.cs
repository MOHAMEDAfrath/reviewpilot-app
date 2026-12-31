using ReviewPilot.Api.Analysis;

namespace ReviewPilot.Tests;

public class SecretTextTests
{
    [Theory]
    [InlineData("password")]
    [InlineData("dbPassword")]
    [InlineData("_password")]
    [InlineData("ClientSecret")]
    [InlineData("ApiKey")]
    [InlineData("API_KEY")]
    [InlineData("access_token")]
    public void A_secret_name_ends_with_a_secret_word(string name)
    {
        Assert.True(SecretText.IsSecretName(name));
    }

    [Theory]
    [InlineData("passwordLabel")]
    [InlineData("SecretName")]
    [InlineData("userName")]
    [InlineData("token")]
    [InlineData("")]
    public void Other_names_are_not_secret(string name)
    {
        Assert.False(SecretText.IsSecretName(name));
    }

    [Theory]
    [InlineData("Summer2026!")]
    [InlineData("k3y-9f2a")]
    [InlineData("hunter2")]
    public void A_real_value_looks_like_a_secret(string value)
    {
        Assert.True(SecretText.IsRealValue(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Password is wrong")] // a sentence
    [InlineData("<your-key>")]        // placeholders
    [InlineData("{password}")]
    [InlineData("***")]
    [InlineData("xxxxxxxx")]
    [InlineData("Password")]          // only the name of a field
    [InlineData("client_secret")]
    [InlineData("user_token")]
    public void Harmless_text_is_not_a_real_value(string value)
    {
        Assert.False(SecretText.IsRealValue(value));
    }
}
