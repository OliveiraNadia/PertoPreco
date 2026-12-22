using System.Text.Json;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace PertoPreco.BuildingBlocks.Messaging;

public interface IEventPublisher
{
    Task PublishAsync(IntegrationEvent @event, CancellationToken ct);
}

/// <summary>Publishes persistent messages with publisher confirms.</summary>
public sealed class RabbitMqEventPublisher(RabbitMqConnection connection, ILogger<RabbitMqEventPublisher> logger) : IEventPublisher
{
    public async Task PublishAsync(IntegrationEvent @event, CancellationToken ct)
    {
        var conn = await connection.GetAsync(ct);
        using var channel = conn.CreateModel();
        channel.ConfirmSelect();
        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.MessageId = @event.EventId.ToString();
        props.CorrelationId = @event.CorrelationId;
        props.Type = @event.EventType;
        props.ContentType = "application/json";
        props.Timestamp = new AmqpTimestamp(@event.OccurredAt.ToUnixTimeSeconds());
        var body = JsonSerializer.SerializeToUtf8Bytes(@event, IntegrationEvent.JsonOptions);
        channel.BasicPublish(MessagingTopology.Exchange, @event.RoutingKey, mandatory: false, props, body);
        channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(10));
        logger.LogInformation("EVENT PUBLISHED {EventType} id={EventId} routingKey={RoutingKey} correlationId={CorrelationId}",
            @event.EventType, @event.EventId, @event.RoutingKey, @event.CorrelationId);
    }
}
