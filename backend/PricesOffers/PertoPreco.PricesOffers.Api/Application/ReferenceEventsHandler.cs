using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.PricesOffers.Api.Domain;
using PertoPreco.PricesOffers.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace PertoPreco.PricesOffers.Api.Application;

/// <summary>
/// Consumes catalogue and supermarket events to keep the local reference copies up to date.
/// Idempotent (inbox table) and order-safe (older snapshots are ignored).
/// When a supermarket or unit is deactivated, its prices immediately leave comparisons (US11).
/// </summary>
public sealed class ReferenceEventsHandler(PricesDbContext db, ILogger<ReferenceEventsHandler> logger) : IIntegrationEventHandler
{
    public const string ConsumerName = "prices.references";

    private sealed record ProductPayload(Guid ProductId, string Name, string Brand, string Ean, string Packaging, string Status);
    private sealed record UnitPayload(Guid UnitId, Guid SupermarketId, string SupermarketName, string Name, string City,
        double? Latitude, double? Longitude, string Status, bool SupermarketActive);
    private sealed record SupermarketPayload(Guid SupermarketId, string Name, string Status);

    public async Task HandleAsync(IntegrationEvent e, CancellationToken ct)
    {
        if (!await db.TryBeginProcessingAsync(e, ConsumerName, ct))
        {
            logger.LogInformation("EVENT SKIPPED (duplicate) {EventType} id={EventId}", e.EventType, e.EventId);
            return;
        }

        var outcome = e.EventType switch
        {
            EventTypes.ProductCreated or EventTypes.ProductUpdated or EventTypes.ProductDeactivated => await UpsertProductAsync(e, ct),
            EventTypes.UnitCreated or EventTypes.UnitUpdated or EventTypes.UnitStatusChanged => await UpsertUnitAsync(e, ct),
            EventTypes.SupermarketUpdated or EventTypes.SupermarketDeactivated => await UpdateSupermarketAsync(e, ct),
            _ => "ignored"
        };
        await db.SaveChangesAsync(ct);
        logger.LogInformation("EVENT PROCESSED {EventType} id={EventId} by {Consumer}: {Outcome}", e.EventType, e.EventId, ConsumerName, outcome);
    }

    private async Task<string> UpsertProductAsync(IntegrationEvent e, CancellationToken ct)
    {
        var p = e.PayloadAs<ProductPayload>();
        var reference = await db.ProductReferences.FindAsync([p.ProductId], ct);
        if (reference is null) db.ProductReferences.Add(reference = new ProductReference { ProductId = p.ProductId });
        else if (reference.LastEventAt > e.OccurredAt) return "stale snapshot ignored";
        reference.Name = p.Name;
        reference.Brand = p.Brand;
        reference.Ean = p.Ean;
        reference.Packaging = p.Packaging;
        reference.Active = p.Status == "Active";
        reference.LastEventAt = e.OccurredAt;
        return $"product reference '{p.Name}' upserted (active={reference.Active})";
    }

    private async Task<string> UpsertUnitAsync(IntegrationEvent e, CancellationToken ct)
    {
        var u = e.PayloadAs<UnitPayload>();
        var reference = await db.UnitReferences.FindAsync([u.UnitId], ct);
        if (reference is null) db.UnitReferences.Add(reference = new UnitReference { UnitId = u.UnitId });
        else if (reference.LastEventAt > e.OccurredAt) return "stale snapshot ignored";
        reference.SupermarketId = u.SupermarketId;
        reference.SupermarketName = u.SupermarketName;
        reference.Name = u.Name;
        reference.City = u.City;
        reference.Latitude = u.Latitude;
        reference.Longitude = u.Longitude;
        reference.UnitActive = u.Status == "Active";
        reference.SupermarketActive = u.SupermarketActive;
        reference.LastEventAt = e.OccurredAt;
        return $"unit reference '{u.Name}' upserted (active={reference.Active})";
    }

    private async Task<string> UpdateSupermarketAsync(IntegrationEvent e, CancellationToken ct)
    {
        var s = e.PayloadAs<SupermarketPayload>();
        var units = await db.UnitReferences.Where(u => u.SupermarketId == s.SupermarketId).ToListAsync(ct);
        foreach (var unit in units)
        {
            unit.SupermarketName = s.Name;
            unit.SupermarketActive = s.Status == "Active";
        }
        return $"{units.Count} unit reference(s) of '{s.Name}' updated (supermarket active={s.Status == "Active"})";
    }
}
