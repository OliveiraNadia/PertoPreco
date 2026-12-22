using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace PertoPreco.BuildingBlocks.Messaging;

/// <summary>Single shared, auto-recovering connection per process. Topology is declared on first connect.</summary>
public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options, ILogger<RabbitMqConnection> logger) : IDisposable
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqOptions Options => _options;
    public bool IsConnected => _connection is { IsOpen: true };

    public async Task<IConnection> GetAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true }) return _connection;
        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;
            var factory = new ConnectionFactory
            {
                HostName = _options.Host,
                Port = _options.Port,
                UserName = _options.User,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost,
                DispatchConsumersAsync = true,
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                ClientProvidedName = AppDomain.CurrentDomain.FriendlyName
            };
            var attempt = 0;
            while (true)
            {
                try
                {
                    _connection = factory.CreateConnection();
                    using var channel = _connection.CreateModel();
                    MessagingTopology.Declare(channel, _options.RetryDelayMs);
                    logger.LogInformation("Connected to RabbitMQ at {Host}:{Port}; topology declared", _options.Host, _options.Port);
                    return _connection;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    attempt++;
                    var delay = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(attempt, 5))));
                    logger.LogWarning("RabbitMQ unavailable (attempt {Attempt}): {Error}. Retrying in {Delay}s",
                        attempt, ex.Message, delay.TotalSeconds);
                    await Task.Delay(delay, ct);
                }
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _connection?.Dispose();
}
