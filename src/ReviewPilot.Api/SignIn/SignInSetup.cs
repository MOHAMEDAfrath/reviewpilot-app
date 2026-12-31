using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using ReviewPilot.Api.Data;

namespace ReviewPilot.Api.SignIn;

/// <summary>
/// Sign in with GitHub. GitHub tells us who the person is once; after that a cookie does.
/// The GitHub token is thrown away, so there is no token to leak.
/// </summary>
public static class SignInSetup
{
    public const string GitHubScheme = "GitHub";

    public static void AddGitHubSignIn(this IServiceCollection services)
    {
        services.AddOptions<GitHubSignInOptions>()
            .BindConfiguration("GitHub")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<DashboardOptions>()
            .BindConfiguration("Dashboard")
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The keys that protect the cookie. In the database, because Render's disk is emptied
        // on every restart, and new keys would sign everyone out.
        services.AddDataProtection()
            .SetApplicationName("ReviewPilot")
            .PersistKeysToDbContext<ReviewPilotDb>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "reviewpilot";
                options.Cookie.HttpOnly = true;              // JavaScript can't read it
                options.Cookie.SameSite = SameSiteMode.Lax;  // other sites can't POST with it
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.Events.OnRedirectToLogin = context =>
                {
                    // An API answers 401. The default would redirect to a login page.
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
            })
            .AddOAuth(GitHubScheme, options =>
            {
                options.AuthorizationEndpoint = "https://github.com/login/oauth/authorize";
                options.TokenEndpoint = "https://github.com/login/oauth/access_token";
                options.UserInformationEndpoint = "https://api.github.com/user";
                options.CallbackPath = "/api/auth/callback";
                options.UsePkce = true;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ClaimActions.MapJsonKey(ClaimTypes.Name, "login"); // becomes User.Identity.Name

                options.Events.OnCreatingTicket = AddUserAsync;
                options.Events.OnAccessDenied = context => // pressed Cancel on GitHub
                {
                    context.Response.Redirect("/");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
                options.Events.OnRemoteFailure = context =>
                {
                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("ReviewPilot.SignIn")
                        .LogWarning(context.Failure, "Sign-in with GitHub failed");
                    context.Response.Redirect("/?signin=failed");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });
        services.AddOptions<OAuthOptions>(GitHubScheme)
            .Configure<IOptions<GitHubSignInOptions>>((options, gitHub) =>
            {
                options.ClientId = gitHub.Value.ClientId;
                options.ClientSecret = gitHub.Value.ClientSecret;
            });
        services.AddAuthorization();
    }

    /// <summary>
    /// Requests arrive through the Cloudflare Worker (or Vite), so the API sees its own address.
    /// Sign-in must use the dashboard's: GitHub sends people there, and https makes the cookie Secure.
    /// It comes from configuration, because anyone can send a fake X-Forwarded-Host header.
    /// </summary>
    public static void UseGitHubSignIn(this WebApplication app)
    {
        var dashboard = new Uri(app.Services.GetRequiredService<IOptions<DashboardOptions>>().Value.PublicUrl);
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Request.Scheme = dashboard.Scheme;
                context.Request.Host = new HostString(dashboard.Authority);
            }
            return next(context);
        });
        app.UseAuthentication();
        app.UseAuthorization();
    }

    /// <summary>Asks GitHub who signed in.</summary>
    private static async Task AddUserAsync(OAuthCreatingTicketContext context)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);

        using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
        response.EnsureSuccessStatusCode();

        using var user = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted));
        context.RunClaimActions(user.RootElement);
    }
}
