using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.SignIn;

namespace ReviewPilot.Tests;

/// <summary>GET /api/me by itself: no web server needed.</summary>
public class GetMeTests
{
    [Fact]
    public void Returns_the_username_of_the_signed_in_person()
    {
        // Giving the identity a type ("Cookies") is what makes it authenticated.
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "octocat")], "Cookies"));

        var result = SignInEndpoints.GetMe(user);

        Assert.Equal("octocat", Assert.IsType<Ok<MeDto>>(result.Result).Value!.Login);
    }

    [Fact]
    public void Returns_401_when_nobody_is_signed_in()
    {
        var result = SignInEndpoints.GetMe(new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.IsType<UnauthorizedHttpResult>(result.Result);
    }
}

/// <summary>The whole sign-in, with a pretend GitHub.</summary>
public class SignInTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Login_sends_the_browser_to_github()
    {
        using var client = Client(new FakeGitHub());

        using var response = await client.GetAsync("/api/auth/login");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://github.com/login/oauth/authorize?", response.Headers.Location!.AbsoluteUri);
        var query = QueryHelpers.ParseQuery(response.Headers.Location.Query);
        Assert.Equal("test-client-id", query["client_id"]);
        // The dashboard's address, not the API's own.
        Assert.Equal($"{ApiFactory.DashboardUrl}/api/auth/callback", query["redirect_uri"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.NotEmpty(query["state"].ToString());
    }

    [Fact]
    public async Task Signing_in_gives_a_safe_cookie_and_signing_out_removes_it()
    {
        var gitHub = new FakeGitHub();
        using var client = Client(gitHub);

        using var callback = await SignInAsync(client);

        Assert.Equal("/reviews", callback.Headers.Location!.OriginalString);
        var cookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("reviewpilot=")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Equal("Bearer test-token", gitHub.UserRequestAuthorization);
        Assert.Equal("octocat", (await client.GetFromJsonAsync<MeDto>("/api/me"))!.Login);

        using var logout = await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
    }

    [Theory]
    [InlineData("?code=test-code&state=made-up", "/?signin=failed")] // not a sign-in we started
    [InlineData("?error=access_denied&state={state}", "/")]          // pressed Cancel on GitHub
    public async Task A_sign_in_that_does_not_succeed_goes_back_without_a_cookie(string query, string expected)
    {
        using var client = Client(new FakeGitHub());
        var state = await StartAsync(client);

        using var response = await client.GetAsync("/api/auth/callback" + query.Replace("{state}", Uri.EscapeDataString(state)));

        Assert.Equal(expected, response.Headers.Location!.OriginalString);
        Assert.DoesNotContain(Cookies(response), c => c.StartsWith("reviewpilot="));
    }

    [Fact]
    public async Task A_refused_code_goes_back_without_a_cookie()
    {
        using var client = Client(new FakeGitHub { RefuseCode = true });

        using var response = await SignInAsync(client);

        Assert.Equal("/?signin=failed", response.Headers.Location!.OriginalString);
        Assert.DoesNotContain(Cookies(response), c => c.StartsWith("reviewpilot="));
    }

    private static IEnumerable<string> Cookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    private static async Task<string> StartAsync(HttpClient client)
    {
        using var login = await client.GetAsync("/api/auth/login");
        return QueryHelpers.ParseQuery(login.Headers.Location!.Query)["state"].ToString();
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client)
    {
        var state = await StartAsync(client);
        return await client.GetAsync($"/api/auth/callback?code=test-code&state={Uri.EscapeDataString(state)}");
    }

    private HttpClient Client(FakeGitHub gitHub) => factory
        .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<OAuthOptions>(SignInSetup.GitHubScheme, o => o.BackchannelHttpHandler = gitHub)))
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(ApiFactory.DashboardUrl),
            AllowAutoRedirect = false,
        });

    /// <summary>Answers the two calls the API makes to GitHub.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        public bool RefuseCode { get; init; }
        public string? UserRequestAuthorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            switch (request.RequestUri!.AbsoluteUri)
            {
                case "https://github.com/login/oauth/access_token":
                    // GitHub answers 200 even when it refuses the code.
                    return Json(RefuseCode
                        ? new { error = "bad_verification_code" }
                        : new { access_token = "test-token", token_type = "bearer" });
                case "https://api.github.com/user":
                    UserRequestAuthorization = request.Headers.Authorization?.ToString();
                    return Json(new { login = "octocat", id = 1 });
                default:
                    throw new InvalidOperationException($"Unexpected call to {request.RequestUri}");
            }
        }

        private static Task<HttpResponseMessage> Json(object body) =>
            Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(body) });
    }
}

[Collection(TestDatabase.Collection)]
public class SignInKeyTests
{
    [PostgresFact]
    public async Task Cookies_still_work_after_the_api_restarts()
    {
        var dbFactory = await TestDatabase.CreateAsync();

        var cookie = StartApi().CreateProtector("test").Protect("octocat");

        Assert.Equal("octocat", StartApi().CreateProtector("test").Unprotect(cookie));

        // A new set of services each time, as after a restart: only the database is shared.
        IDataProtectionProvider StartApi()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped(_ => dbFactory.CreateDbContext());
            services.AddDataProtection().SetApplicationName("ReviewPilot").PersistKeysToDbContext<ReviewPilotDb>();
            return services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>();
        }
    }
}
