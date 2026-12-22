using System.Collections.Concurrent;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace PertoPreco.Notifications.Worker.Application;

public enum DeliveryStatus { Sent, Skipped, Failed }

public sealed record DeliveryRecord(Guid EventId, string EventType, string Title, string Description, DeliveryStatus Status,
    string Detail, int? HttpStatus, DateTimeOffset At, string CorrelationId);

public interface ITeamsNotifier
{
    bool IsConfigured { get; }
    Task<(bool Success, int? HttpStatus, string Detail)> SendAsync(TeamsMessage message, CancellationToken ct);
}

/// <summary>Posts Adaptive Cards to the Teams webhook. The URL is never logged.</summary>
public sealed class TeamsNotifier(HttpClient http, IOptions<TeamsOptions> options) : ITeamsNotifier
{
    public bool IsConfigured => options.Value.IsConfigured;

    public async Task<(bool Success, int? HttpStatus, string Detail)> SendAsync(TeamsMessage message, CancellationToken ct)
    {
        if (!IsConfigured) return (false, null, "Webhook do Teams não configurado (variável TEAMS_WEBHOOK_URL).");
        try
        {
            using var response = await http.PostAsJsonAsync(options.Value.WebhookUrl, TeamsMessageBuilder.ToAdaptiveCard(message), ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            var detail = body.Length > 200 ? body[..200] : body;
            return (response.IsSuccessStatusCode, (int)response.StatusCode,
                response.IsSuccessStatusCode ? "Entregue ao Teams" : $"Teams respondeu {(int)response.StatusCode}: {detail}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return (false, null, $"Falha de comunicação com o Teams: {ex.GetType().Name}");
        }
    }
}

/// <summary>In-memory log of the latest deliveries (exposed for the demo; the full record is in the JSON logs).</summary>
public sealed class DeliveryLog
{
    private const int Capacity = 200;
    private readonly ConcurrentQueue<DeliveryRecord> _records = new();
    private readonly ConcurrentDictionary<Guid, byte> _processed = new();

    public void Add(DeliveryRecord record)
    {
        _records.Enqueue(record);
        while (_records.Count > Capacity && _records.TryDequeue(out var old)) _processed.TryRemove(old.EventId, out _);
    }

    /// <summary>Idempotency guard: true only the first time an event id is seen (bounded window).</summary>
    public bool TryMarkSeen(Guid eventId) => _processed.TryAdd(eventId, 0);

    public void Forget(Guid eventId) => _processed.TryRemove(eventId, out _);

    public IReadOnlyList<DeliveryRecord> Latest(int take) => _records.Reverse().Take(take).ToList();
}
