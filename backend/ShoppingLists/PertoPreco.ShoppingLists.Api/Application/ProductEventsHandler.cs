using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.ShoppingLists.Api.Domain;
using PertoPreco.ShoppingLists.Api.Infrastructure;

namespace PertoPreco.ShoppingLists.Api.Application;

/// <summary>Keeps the product snapshot of list items in sync with the catalogue (idempotent).</summary>
public sealed class ProductEventsHandler(ShoppingListsDbContext db, ILogger<ProductEventsHandler> logger) : IIntegrationEventHandler
{
    public const string ConsumerName = "shoppinglists.products";

    private sealed record ProductPayload(Guid ProductId, string Name, string Brand, string Packaging, string Status);

    public async Task HandleAsync(IntegrationEvent e, CancellationToken ct)
    {
        if (!await db.TryBeginProcessingAsync(e, ConsumerName, ct))
        {
            logger.LogInformation("EVENT SKIPPED (duplicate) {EventType} id={EventId}", e.EventType, e.EventId);
            return;
        }
        var p = e.PayloadAs<ProductPayload>();
        var items = await db.Items.Where(i => i.ProductId == p.ProductId).ToListAsync(ct);
        foreach (var item in items)
            item.Refresh(new ProductSnapshot(p.ProductId, p.Name, p.Brand, p.Packaging, p.Status == "Active"));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("EVENT PROCESSED {EventType} id={EventId} by {Consumer}: {Count} list item(s) refreshed for product '{Name}'",
            e.EventType, e.EventId, ConsumerName, items.Count, p.Name);
    }
}
