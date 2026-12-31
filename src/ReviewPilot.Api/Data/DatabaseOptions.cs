using System.ComponentModel.DataAnnotations;

namespace ReviewPilot.Api.Data;

/// <summary>The "ConnectionStrings" section. The value comes from user-secrets or app settings.</summary>
public sealed class DatabaseOptions
{
    [Required(ErrorMessage = "ConnectionStrings:ReviewPilot is not set (user-secrets locally, app settings when deployed).")]
    public string ReviewPilot { get; set; } = "";
}
