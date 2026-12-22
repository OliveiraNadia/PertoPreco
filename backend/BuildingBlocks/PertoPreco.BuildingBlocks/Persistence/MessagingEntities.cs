using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Messaging;

namespace PertoPreco.BuildingBlocks.Persistence;

/// <summary>Transactional outbox row: saved in the same transaction as the business change.</summary>
public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = "";
    public string Source { get; set; } = "";
    public string CorrelationId { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }

    public static OutboxMessage From(IntegrationEvent e) => new()
    {
        Id = e.EventId,
        EventType = e.EventType,
        Source = e.Source,
        CorrelationId = e.CorrelationId,
        OccurredAt = e.OccurredAt,
        Payload = e.Payload.GetRawText()
    };

    public IntegrationEvent ToEvent() =>
        new(Id, EventType, Source, OccurredAt, CorrelationId, JsonDocument.Parse(Payload).RootElement.Clone());
}

/// <summary>Inbox record guaranteeing idempotent consumption (one row per event per consumer).</summary>
public sealed class ProcessedMessage
{
    public Guid EventId { get; set; }
    public string Consumer { get; set; } = "";
    public string EventType { get; set; } = "";
    public DateTimeOffset ProcessedAt { get; set; }
}

public interface IMessagingDbContext
{
    DbSet<OutboxMessage> OutboxMessages { get; }
    DbSet<ProcessedMessage> ProcessedMessages { get; }
}

public static class MessagingModelExtensions
{
    public static ModelBuilder AddMessagingTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("outbox_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.EventType).HasMaxLength(100).IsRequired();
            b.Property(x => x.Source).HasMaxLength(50).IsRequired();
            b.Property(x => x.CorrelationId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.LastError).HasMaxLength(1000);
            b.HasIndex(x => x.PublishedAt).HasFilter("\"PublishedAt\" IS NULL");
        });
        modelBuilder.Entity<ProcessedMessage>(b =>
        {
            b.ToTable("processed_messages");
            b.HasKey(x => new { x.EventId, x.Consumer });
            b.Property(x => x.Consumer).HasMaxLength(100);
            b.Property(x => x.EventType).HasMaxLength(100);
        });
        return modelBuilder;
    }

    /// <summary>Stages an event in the outbox; it is persisted by the caller's SaveChanges.</summary>
    public static void EnqueueEvent(this IMessagingDbContext db, string source, string eventType, object payload) =>
        db.OutboxMessages.Add(OutboxMessage.From(
            IntegrationEvent.Create(source, eventType, payload, Http.CorrelationContext.Current)));

    /// <summary>
    /// Returns false when the event was already processed by this consumer (duplicate delivery).
    /// Otherwise stages the inbox record so it commits atomically with the handler's changes.
    /// </summary>
    public static async Task<bool> TryBeginProcessingAsync(this IMessagingDbContext db, IntegrationEvent e, string consumer, CancellationToken ct)
    {
        if (await db.ProcessedMessages.AnyAsync(p => p.EventId == e.EventId && p.Consumer == consumer, ct))
            return false;
        db.ProcessedMessages.Add(new ProcessedMessage
        {
            EventId = e.EventId,
            Consumer = consumer,
            EventType = e.EventType,
            ProcessedAt = DateTimeOffset.UtcNow
        });
        return true;
    }
}
