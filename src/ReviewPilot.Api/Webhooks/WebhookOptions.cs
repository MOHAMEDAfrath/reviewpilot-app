using System.ComponentModel.DataAnnotations;

namespace ReviewPilot.Api.Webhooks;

/// <summary>Bound from the "GitHub" configuration section.</summary>
public sealed class WebhookOptions
{
    [Required]
    public string WebhookSecret { get; init; } = "";
}
