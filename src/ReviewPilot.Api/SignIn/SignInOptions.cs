using System.ComponentModel.DataAnnotations;

namespace ReviewPilot.Api.SignIn;

/// <summary>Bound from the "GitHub" configuration section.</summary>
public sealed class GitHubSignInOptions
{
    [Required]
    public string ClientId { get; init; } = "";

    [Required(ErrorMessage = "GitHub:ClientSecret is not set (user-secrets locally, app settings when deployed).")]
    public string ClientSecret { get; init; } = "";
}

/// <summary>Bound from the "Dashboard" configuration section.</summary>
public sealed class DashboardOptions
{
    /// <summary>The address people type, for example http://localhost:5173. GitHub sends them back there.</summary>
    [Required(ErrorMessage = "Dashboard:PublicUrl is not set.")]
    [Url]
    public string PublicUrl { get; init; } = "";

    /// <summary>Visitors who are not signed in see this GitHub user's reviews, as a demo.</summary>
    [Required(ErrorMessage = "Dashboard:DemoOwner is not set.")]
    public string DemoOwner { get; init; } = "";
}
