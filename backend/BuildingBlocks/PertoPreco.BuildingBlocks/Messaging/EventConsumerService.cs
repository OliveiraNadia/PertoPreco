using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PertoPreco.BuildingBlocks.Http;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PertoPreco.BuildingBlocks.Messaging;

public interface IIntegrationEventHandler
{
    /// <summary>Handles one event. Throwing triggers retry and, after the limit, the dead-letter queue.</summary>
    Task HandleAsync(IntegrationEvent @event, CancellationToken ct);
}

/// <summary>
/// Generic consumer: one queue, manual ack, delayed retry through the retry queue
/// (TTL + dead-letter back to the main queue) and a DLQ after MaxRetries.
/// The handler is resolved in its own DI scope for each message.
/// </summary>
public sealed class EventConsumerService<THandler>(
    MessagingTopology.ConsumerQueue queue,
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<EventConsumerService<THandler>> logger) : BackgroundService
    where THandler : IIntegrationEventHandler
{
    private const string RetryHeader = "x-retry-count";
    private IModel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var conn = await connection.GetAsync(stoppingToken);
        _channel = conn.CreateModel();
        _channel.BasicQos(0, 10, false);
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += (_, delivery) => OnMessageAsync(delivery, stoppingToken);
        _channel.BasicConsume(queue.Name, autoAck: false, consumer);
        logger.LogInformation("Consumer started on queue {Queue}", queue.Name);
        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { });
    }

    private async Task OnMessageAsync(BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        var channel = _channel!;
        var retries = ReadRetryCount(delivery.BasicProperties);
        IntegrationEvent? evt = null;
        try
        {
            evt = JsonSerializer.Deserialize<IntegrationEvent>(delivery.Body.Span, IntegrationEvent.JsonOptions)
                  ?? throw new JsonException("Empty message");
            CorrelationContext.Current = evt.CorrelationId;
            using var _ = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = evt.CorrelationId });
            logger.LogInformation("EVENT RECEIVED {EventType} id={EventId} queue={Queue} attempt={Attempt}",
                evt.EventType, evt.EventId, queue.Name, retries + 1);

            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<THandler>();
            await handler.HandleAsync(evt, ct);
            channel.BasicAck(delivery.DeliveryTag, false);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Malformed message on {Queue}; sending straight to DLQ", queue.Name);
            Forward(channel, delivery, queue.DeadLetterQueue, retries, ex.Message);
            channel.BasicAck(delivery.DeliveryTag, false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var target = retries < connection.Options.MaxRetries ? queue.RetryQueue : queue.DeadLetterQueue;
            logger.LogError(ex, "EVENT FAILED {EventType} id={EventId} attempt={Attempt}; forwarding to {Target}",
                evt?.EventType, evt?.EventId, retries + 1, target);
            Forward(channel, delivery, target, retries + 1, ex.Message);
            if (target == queue.DeadLetterQueue) PublishFailure(channel, evt, ex.Message);
            channel.BasicAck(delivery.DeliveryTag, false);
        }
    }

    /// <summary>Raises a critical-error event (notified on Teams) when a message is dead-lettered.</summary>
    private void PublishFailure(IModel channel, IntegrationEvent? failed, string error)
    {
        if (failed is null || failed.EventType == EventTypes.EventProcessingFailed) return; // never loop on our own alerts
        var alert = IntegrationEvent.Create(EventSources.Platform, EventTypes.EventProcessingFailed, new
        {
            FailedEventId = failed.EventId,
            FailedEventType = failed.EventType,
            Queue = queue.Name,
            Error = error.Length > 300 ? error[..300] : error
        }, failed.CorrelationId);
        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.MessageId = alert.EventId.ToString();
        props.Type = alert.EventType;
        props.ContentType = "application/json";
        channel.BasicPublish(MessagingTopology.Exchange, alert.RoutingKey, false, props,
            JsonSerializer.SerializeToUtf8Bytes(alert, IntegrationEvent.JsonOptions));
        logger.LogError("EVENT DEAD-LETTERED {EventType} id={EventId} queue={Queue}; alert {AlertId} published",
            failed.EventType, failed.EventId, queue.DeadLetterQueue, alert.EventId);
    }

    private static int ReadRetryCount(IBasicProperties props) =>
        props.Headers is not null && props.Headers.TryGetValue(RetryHeader, out var v) && v is int i ? i : 0;

    private static void Forward(IModel channel, BasicDeliverEventArgs delivery, string targetQueue, int retryCount, string error)
    {
        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.MessageId = delivery.BasicProperties.MessageId;
        props.CorrelationId = delivery.BasicProperties.CorrelationId;
        props.Type = delivery.BasicProperties.Type;
        props.ContentType = "application/json";
        props.Headers = new Dictionary<string, object>
        {
            [RetryHeader] = retryCount,
            ["x-last-error"] = error.Length > 500 ? error[..500] : error
        };
        channel.BasicPublish("", targetQueue, false, props, delivery.Body);
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        base.Dispose();
    }
}

public static class EventConsumerExtensions
{
    public static IServiceCollection AddEventConsumer<THandler>(this IServiceCollection services, MessagingTopology.ConsumerQueue queue)
        where THandler : class, IIntegrationEventHandler
    {
        services.AddScoped<THandler>();
        services.AddHostedService(sp => ActivatorUtilities.CreateInstance<EventConsumerService<THandler>>(sp, queue));
        return services;
    }
}
