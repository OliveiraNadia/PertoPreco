namespace PertoPreco.BuildingBlocks.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string User { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    /// <summary>Delay before a failed message is redelivered from the retry queue.</summary>
    public int RetryDelayMs { get; set; } = 5000;
    /// <summary>Attempts after the first failure before the message goes to the DLQ.</summary>
    public int MaxRetries { get; set; } = 3;
}
