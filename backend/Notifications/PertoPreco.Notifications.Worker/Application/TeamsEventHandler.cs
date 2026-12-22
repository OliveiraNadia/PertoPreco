using Microsoft.Extensions.Options;
using PertoPreco.BuildingBlocks.Messaging;

namespace PertoPreco.Notifications.Worker.Application;

/// <summary>
/// Consumes every platform event; relevant ones become a Teams notification.
/// Transient Teams failures throw so the broker retries (3x, then DLQ).
/// </summary>
public sealed class TeamsEventHandler(ITeamsNotifier notifier, DeliveryLog log, IOptions<TeamsOptions> options, ILogger<TeamsEventHandler> logger)
    : IIntegrationEventHandler
{
    public const string SeedCorrelationId = "demo-seed";

    public async Task HandleAsync(IntegrationEvent e, CancellationToken ct)
    {
        if (!log.TryMarkSeen(e.EventId))
        {
            logger.LogInformation("EVENT SKIPPED (duplicate) {EventType} id={EventId}", e.EventType, e.EventId);
            return;
        }
        var message = TeamsMessageBuilder.Build(e);

        string? skipReason =
            !options.Value.Events.Contains(e.EventType, StringComparer.OrdinalIgnoreCase) ? "Tipo de evento não configurado para notificação" :
            e.CorrelationId == SeedCorrelationId ? "Evento da carga inicial de demonstração" :
            !notifier.IsConfigured ? "Webhook do Teams não configurado (TEAMS_WEBHOOK_URL vazio)" : null;

        if (skipReason is not null)
        {
            log.Add(new DeliveryRecord(e.EventId, e.EventType, message.Title, message.Description, DeliveryStatus.Skipped, skipReason, null, DateTimeOffset.UtcNow, e.CorrelationId));
            logger.LogInformation("TEAMS SKIPPED {EventType} id={EventId}: {Reason}", e.EventType, e.EventId, skipReason);
            return;
        }

        var (success, status, detail) = await notifier.SendAsync(message, ct);
        log.Add(new DeliveryRecord(e.EventId, e.EventType, message.Title, message.Description,
            success ? DeliveryStatus.Sent : DeliveryStatus.Failed, detail, status, DateTimeOffset.UtcNow, e.CorrelationId));
        if (success)
        {
            logger.LogInformation("TEAMS SENT {EventType} id={EventId} http={Status}", e.EventType, e.EventId, status);
            return;
        }
        logger.LogWarning("TEAMS FAILED {EventType} id={EventId} http={Status}: {Detail}", e.EventType, e.EventId, status, detail);
        var transient = status is null or 408 or 429 or >= 500;
        if (transient)
        {
            log.Forget(e.EventId); // allow the broker redelivery to try again
            throw new HttpRequestException($"Teams webhook transient failure: {detail}");
        }
    }
}
