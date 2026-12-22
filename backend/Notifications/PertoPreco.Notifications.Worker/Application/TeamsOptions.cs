namespace PertoPreco.Notifications.Worker.Application;

/// <summary>Teams integration settings. The webhook URL comes only from the environment (Teams__WebhookUrl).</summary>
public sealed class TeamsOptions
{
    public const string SectionName = "Teams";
    public string? WebhookUrl { get; set; }
    public string[] Events { get; set; } = [];
    public int TimeoutSeconds { get; set; } = 10;
    public bool IsConfigured => Uri.TryCreate(WebhookUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;
}
