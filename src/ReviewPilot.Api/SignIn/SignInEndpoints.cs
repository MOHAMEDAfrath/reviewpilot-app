using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ReviewPilot.Api.SignIn;

/// <summary>Who is signed in: their GitHub username.</summary>
public sealed record MeDto(string Login);

public static class SignInEndpoints
{
    public static void MapSignIn(this IEndpointRouteBuilder app)
    {
        // Sends the browser to GitHub, then back to the reviews.
        // GET /api/auth/callback is handled by AddOAuth.
        app.MapGet("/api/auth/login", () => TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = "/reviews" }, [SignInSetup.GitHubScheme]));

        // POST, so that a link or an image on another site can't sign people out.
        app.MapPost("/api/auth/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return TypedResults.NoContent();
        });

        app.MapGet("/api/me", GetMe);
    }

    /// <summary>The signed-in person, or 401.</summary>
    public static Results<Ok<MeDto>, UnauthorizedHttpResult> GetMe(ClaimsPrincipal user)
    {
        var login = user.Identity?.Name;

        if (login is null)
            return TypedResults.Unauthorized();

        return TypedResults.Ok(new MeDto(login));
    }
}
