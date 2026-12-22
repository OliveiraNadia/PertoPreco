using Microsoft.EntityFrameworkCore;
using PertoPreco.PricesOffers.Api.Infrastructure;

namespace PertoPreco.PricesOffers.Api.Application;

/// <summary>Read access to the local replicas built from Products and Supermarkets events.</summary>
public sealed class ReferenceDataService(PricesDbContext db)
{
    public async Task<IReadOnlyList<ProductReferenceResponse>> ProductsAsync(bool? active, CancellationToken ct) =>
        await db.ProductReferences.AsNoTracking()
            .Where(p => active == null || p.Active == active)
            .OrderBy(p => p.Name)
            .Select(p => new ProductReferenceResponse(p.ProductId, p.Name, p.Brand, p.Ean, p.Packaging, p.Active, p.LastEventAt))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<UnitReferenceResponse>> UnitsAsync(bool? active, CancellationToken ct) =>
        await db.UnitReferences.AsNoTracking()
            .Where(u => active == null || (u.UnitActive && u.SupermarketActive) == active)
            .OrderBy(u => u.SupermarketName).ThenBy(u => u.Name)
            .Select(u => new UnitReferenceResponse(u.UnitId, u.SupermarketId, u.SupermarketName, u.Name, u.City, u.Latitude, u.Longitude,
                u.UnitActive && u.SupermarketActive, u.LastEventAt))
            .ToListAsync(ct);
}
