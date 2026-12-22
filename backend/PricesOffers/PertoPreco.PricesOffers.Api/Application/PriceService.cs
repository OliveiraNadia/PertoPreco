using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.PricesOffers.Api.Domain;
using PertoPreco.PricesOffers.Api.Infrastructure;

namespace PertoPreco.PricesOffers.Api.Application;

public interface IPriceService
{
    Task<IReadOnlyList<PriceResponse>> ListAsync(PriceQuery query, CancellationToken ct);
    Task<PriceResponse> GetAsync(Guid id, CancellationToken ct);
    Task<PriceResponse> CreateAsync(PriceRequest request, CancellationToken ct);
    Task<PriceResponse> UpdateAsync(Guid id, PriceRequest request, CancellationToken ct);
    Task DeactivateAsync(Guid id, CancellationToken ct);
    Task<PriceResponse> ReviewAsync(Guid id, bool approve, CancellationToken ct);
    Task<IReadOnlyList<PriceHistoryResponse>> HistoryAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<PriceLookupItem>> LookupAsync(IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> unitIds, CancellationToken ct);
    Task<IReadOnlyList<PriceResponse>> CurrentOffersAsync(double? latitude, double? longitude, double? radiusKm, CancellationToken ct);
}

public sealed class PriceService(PricesDbContext db, TimeProvider clock, ILogger<PriceService> logger) : IPriceService
{
    public const string Source = EventSources.Prices;

    private DateTimeOffset Now => clock.GetUtcNow();

    private IQueryable<Price> Query() => db.Prices.Include(p => p.Product).Include(p => p.Unit);

    public async Task<IReadOnlyList<PriceResponse>> ListAsync(PriceQuery query, CancellationToken ct)
    {
        var now = Now;
        var q = Query().AsNoTracking();
        if (query.ProductId is not null) q = q.Where(p => p.ProductId == query.ProductId);
        if (query.UnitId is not null) q = q.Where(p => p.UnitId == query.UnitId);
        if (query.Status is not null) q = q.Where(p => p.Status == query.Status);
        else if (!query.OnlyCurrent) q = q.Where(p => p.Status != PriceStatus.Inactive);
        if (query.OffersOnly) q = q.Where(p => p.IsOffer);
        if (query.OnlyCurrent) q = OnlyCurrent(q, now);
        var prices = await q.OrderBy(p => p.Product!.Name).ThenBy(p => p.Amount).ToListAsync(ct);
        return prices.Select(p => p.ToResponse(now)).ToList();
    }

    public async Task<PriceResponse> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct, track: false)).ToResponse(Now);

    public async Task<PriceResponse> CreateAsync(PriceRequest r, CancellationToken ct)
    {
        await EnsureReferencesAsync(r.ProductId, r.UnitId, ct);
        if (await db.Prices.AnyAsync(p => p.ProductId == r.ProductId && p.UnitId == r.UnitId && p.Status != PriceStatus.Inactive, ct))
            throw new ConflictException("Já existe um preço ativo para este produto nesta unidade. Atualize-o (PUT) em vez de criar outro.");

        var average = await RegionalAverageAsync(r.ProductId, null, ct);
        var price = Price.Create(r.ProductId, r.UnitId, r.ToTerms(), average, Now);
        db.Prices.Add(price); // relationship fix-up links the tracked product/unit references
        EnqueuePublicationEvents(price, EventTypes.PricePublished, offerChanged: price.IsOffer);
        await db.SaveChangesAsync(ct); // price + history + outbox events in one transaction
        logger.LogInformation("Price {PriceId} created: product {ProductId} unit {UnitId} R$ {Amount} status {Status}",
            price.Id, price.ProductId, price.UnitId, price.Amount, price.Status);
        return price.ToResponse(Now);
    }

    public async Task<PriceResponse> UpdateAsync(Guid id, PriceRequest r, CancellationToken ct)
    {
        var price = await LoadAsync(id, ct);
        if (r.ProductId != price.ProductId || r.UnitId != price.UnitId)
            throw new DomainValidationException("ProductId", "Produto e unidade de um preço não podem ser alterados.");
        var wasOffer = price.IsOffer;
        var previousAmount = price.Amount;
        var average = await RegionalAverageAsync(price.ProductId, price.Id, ct);
        price.Update(r.ToTerms(), average, Now);
        EnqueuePublicationEvents(price, EventTypes.PriceUpdated, offerChanged: price.IsOffer && (!wasOffer || previousAmount != price.Amount));
        await db.SaveChangesAsync(ct);
        return price.ToResponse(Now);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct)
    {
        var price = await LoadAsync(id, ct);
        if (price.Status == PriceStatus.Inactive) return;
        price.Deactivate(Now);
        db.EnqueueEvent(Source, EventTypes.PriceDeactivated, price.ToEvent());
        await db.SaveChangesAsync(ct);
    }

    public async Task<PriceResponse> ReviewAsync(Guid id, bool approve, CancellationToken ct)
    {
        var price = await LoadAsync(id, ct);
        price.Review(approve, Now);
        if (approve) EnqueuePublicationEvents(price, EventTypes.PricePublished, offerChanged: price.IsOffer);
        else db.EnqueueEvent(Source, EventTypes.PriceDeactivated, price.ToEvent());
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Price {PriceId} review decision: {Decision}", id, approve ? "approved" : "rejected");
        return price.ToResponse(Now);
    }

    public async Task<IReadOnlyList<PriceHistoryResponse>> HistoryAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Prices.AnyAsync(p => p.Id == id, ct)) throw new NotFoundException("Preço", id);
        return await db.PriceHistory.AsNoTracking().Where(h => h.PriceId == id).OrderByDescending(h => h.ChangedAt)
            .Select(h => new PriceHistoryResponse(h.Id, h.ChangeType, h.Amount, h.RegularAmount, h.IsOffer, h.Status, h.ValidFrom, h.ValidUntil, h.ChangedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PriceLookupItem>> LookupAsync(IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> unitIds, CancellationToken ct)
    {
        if (productIds.Count == 0) return [];
        var now = Now;
        var q = db.Prices.AsNoTracking()
            .Where(p => productIds.Contains(p.ProductId) && p.Status != PriceStatus.Inactive)
            .Where(p => p.Product!.Active && p.Unit!.UnitActive && p.Unit.SupermarketActive);
        if (unitIds.Count > 0) q = q.Where(p => unitIds.Contains(p.UnitId));
        var prices = await q.ToListAsync(ct);
        return prices.Select(p => new PriceLookupItem(p.Id, p.ProductId, p.UnitId, p.Amount, p.RegularAmount, p.IsOffer,
            p.IsSponsored, p.ValidUntil, p.UpdatedAt, p.ValidityAt(now))).ToList();
    }

    public async Task<IReadOnlyList<PriceResponse>> CurrentOffersAsync(double? latitude, double? longitude, double? radiusKm, CancellationToken ct)
    {
        var now = Now;
        var offers = await OnlyCurrent(Query().AsNoTracking().Where(p => p.IsOffer), now)
            .OrderByDescending(p => p.IsSponsored).ThenBy(p => p.ValidUntil).ToListAsync(ct);
        if (latitude is null || longitude is null) return offers.Select(o => o.ToResponse(now)).ToList();
        var radius = radiusKm ?? 5;
        if (radius is < 1 or > 20) throw new DomainValidationException("RadiusKm", "O raio deve estar entre 1 e 20 km.");
        return offers
            .Where(o => o.Unit!.Latitude is not null &&
                        GeoMath.HaversineKm(latitude.Value, longitude.Value, o.Unit.Latitude.Value, o.Unit.Longitude!.Value) <= radius)
            .Select(o => o.ToResponse(now)).ToList();
    }

    private static IQueryable<Price> OnlyCurrent(IQueryable<Price> q, DateTimeOffset now) =>
        q.Where(p => p.Status == PriceStatus.Active && p.ValidFrom <= now && p.ValidUntil >= now
                     && p.Product!.Active && p.Unit!.UnitActive && p.Unit.SupermarketActive);

    /// <summary>Average of the other current prices of the product (the "regional average" of US11).</summary>
    private async Task<decimal?> RegionalAverageAsync(Guid productId, Guid? ignorePriceId, CancellationToken ct)
    {
        var now = Now;
        var amounts = await db.Prices.AsNoTracking()
            .Where(p => p.ProductId == productId && p.Id != ignorePriceId && p.Status == PriceStatus.Active
                        && p.ValidFrom <= now && p.ValidUntil >= now)
            .Select(p => p.Amount).ToListAsync(ct);
        return amounts.Count == 0 ? null : Math.Round(amounts.Average(), 2);
    }

    private void EnqueuePublicationEvents(Price price, string publishedEventType, bool offerChanged)
    {
        if (price.Status == PriceStatus.UnderReview)
        {
            db.EnqueueEvent(Source, EventTypes.PriceFlaggedForReview, price.ToEvent());
            logger.LogWarning("Price {PriceId} flagged for review: {Reason}", price.Id, price.ReviewReason);
            return;
        }
        db.EnqueueEvent(Source, publishedEventType, price.ToEvent());
        if (offerChanged) db.EnqueueEvent(Source, EventTypes.OfferPublished, price.ToEvent());
    }

    private async Task EnsureReferencesAsync(Guid productId, Guid unitId, CancellationToken ct)
    {
        var product = await db.ProductReferences.FindAsync([productId], ct)
            ?? throw new DomainValidationException("ProductId", "Produto desconhecido pelo serviço de preços (aguarde a sincronização do catálogo).");
        if (!product.Active) throw new DomainValidationException("ProductId", "Produto inativo não pode receber preço.");
        var unit = await db.UnitReferences.FindAsync([unitId], ct)
            ?? throw new DomainValidationException("UnitId", "Unidade desconhecida pelo serviço de preços (aguarde a sincronização).");
        if (!unit.Active) throw new DomainValidationException("UnitId", "A unidade não está ativa (aprovação pendente ou supermercado inativo).");
    }

    private async Task<Price> LoadAsync(Guid id, CancellationToken ct, bool track = true)
    {
        var q = Query();
        if (!track) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Preço", id);
    }
}
