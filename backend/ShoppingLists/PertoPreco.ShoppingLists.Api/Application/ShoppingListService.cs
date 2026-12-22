using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.ShoppingLists.Api.Domain;
using PertoPreco.ShoppingLists.Api.Infrastructure;

namespace PertoPreco.ShoppingLists.Api.Application;

public interface IShoppingListService
{
    Task<IReadOnlyList<ShoppingListResponse>> ListAsync(CancellationToken ct);
    Task<ShoppingListResponse> GetAsync(Guid id, CancellationToken ct);
    Task<ShoppingListResponse> CreateAsync(ShoppingListRequest request, CancellationToken ct);
    Task<ShoppingListResponse> UpdateAsync(Guid id, ShoppingListRequest request, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
    Task<ShoppingListResponse> AddItemAsync(Guid id, AddItemRequest request, CancellationToken ct);
    Task<ShoppingListResponse> UpdateItemAsync(Guid id, Guid itemId, int quantity, CancellationToken ct);
    Task<ShoppingListResponse> RemoveItemAsync(Guid id, Guid itemId, CancellationToken ct);
    Task<ComparisonResponse> CompareAsync(Guid id, ComparisonQuery query, CancellationToken ct);
}

public sealed class ShoppingListService(
    ShoppingListsDbContext db,
    IProductsClient products,
    ISupermarketsClient supermarkets,
    IPricesClient prices,
    TimeProvider clock,
    ILogger<ShoppingListService> logger) : IShoppingListService
{
    public async Task<IReadOnlyList<ShoppingListResponse>> ListAsync(CancellationToken ct) =>
        (await db.ShoppingLists.AsNoTracking().OrderByDescending(l => l.UpdatedAt).ToListAsync(ct)).Select(l => l.ToResponse()).ToList();

    public async Task<ShoppingListResponse> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct)).ToResponse();

    public async Task<ShoppingListResponse> CreateAsync(ShoppingListRequest r, CancellationToken ct)
    {
        var list = ShoppingList.Create(r.Name, r.OwnerName, r.Latitude, r.Longitude, r.RadiusKm);
        db.ShoppingLists.Add(list);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Shopping list {ListId} '{Name}' created", list.Id, list.Name);
        return list.ToResponse();
    }

    public async Task<ShoppingListResponse> UpdateAsync(Guid id, ShoppingListRequest r, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct);
        list.Update(r.Name, r.OwnerName, r.Latitude, r.Longitude, r.RadiusKm);
        await db.SaveChangesAsync(ct);
        return list.ToResponse();
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct);
        db.ShoppingLists.Remove(list);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Shopping list {ListId} deleted", id);
    }

    /// <summary>Validates the product synchronously against the Catalogue before adding it (REST call).</summary>
    public async Task<ShoppingListResponse> AddItemAsync(Guid id, AddItemRequest r, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct);
        var product = await products.GetAsync(r.ProductId, ct)
                      ?? throw new DomainValidationException("ProductId", "Produto não encontrado no catálogo.");
        if (product.Status != "Active")
            throw new DomainValidationException("ProductId", "Produto inativo não pode ser adicionado à lista.");
        var before = list.Items.Count;
        list.AddItem(new ProductSnapshot(product.Id, product.Name, product.Brand, product.Packaging, true), r.Quantity);
        if (list.Items.Count > before) db.Items.Add(list.Items[^1]);
        await db.SaveChangesAsync(ct);
        return list.ToResponse();
    }

    public async Task<ShoppingListResponse> UpdateItemAsync(Guid id, Guid itemId, int quantity, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct);
        list.ChangeQuantity(itemId, quantity);
        await db.SaveChangesAsync(ct);
        return list.ToResponse();
    }

    public async Task<ShoppingListResponse> RemoveItemAsync(Guid id, Guid itemId, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct);
        list.RemoveItem(itemId);
        await db.SaveChangesAsync(ct);
        return list.ToResponse();
    }

    /// <summary>
    /// Compares the list across the stores in the radius. Synchronous orchestration:
    /// Supermarkets (stores in radius) → Prices (batch lookup) → domain calculation.
    /// </summary>
    public async Task<ComparisonResponse> CompareAsync(Guid id, ComparisonQuery q, CancellationToken ct)
    {
        var list = await LoadAsync(id, ct, track: false);
        var latitude = q.Latitude ?? list.Latitude;
        var longitude = q.Longitude ?? list.Longitude;
        if (!GeoMath.IsValidCoordinate(latitude, longitude))
            throw new DomainValidationException("Latitude", "Informe uma localização válida para comparar (nenhuma distância é calculada sem coordenadas).");
        var radius = ShoppingList.ValidateRadius(q.RadiusKm ?? list.RadiusKm);
        var now = clock.GetUtcNow();

        if (list.Items.Count == 0)
            return new ComparisonResponse(list.Id, list.Name, 0, latitude!.Value, longitude!.Value, radius, q.SortBy, 0, null, null, null,
                "A lista está vazia. Adicione produtos para comparar.", [], now);

        var units = await supermarkets.FindActiveUnitsAsync(latitude!.Value, longitude!.Value, radius, ct);
        if (units.Count == 0)
        {
            var suggestion = Math.Min(ShoppingList.MaxRadiusKm, Math.Max(radius * 2, 5));
            return new ComparisonResponse(list.Id, list.Name, list.Items.Count, latitude.Value, longitude.Value, radius, q.SortBy, 0, null, null, null,
                $"Nenhum supermercado ativo em {radius:0.#} km. Tente ampliar o raio para {suggestion:0.#} km.", [], now);
        }

        var lookup = await prices.LookupAsync(list.Items.Select(i => i.ProductId), units.Select(u => u.Id), ct);
        var outcome = ComparisonCalculator.Compare(
            list.Items.Select(i => new ComparisonListItem(i.ProductId, i.ProductName, i.Packaging, i.Quantity)).ToList(),
            units.Select(u => new CandidateStore(u.Id, u.SupermarketId, u.SupermarketName, u.Name, $"{u.Address}, {u.City}", u.DistanceKm ?? 0)).ToList(),
            lookup.Select(p => new CandidatePrice(p.ProductId, p.UnitId, p.Amount, p.RegularAmount, p.IsOffer, p.IsSponsored, p.UpdatedAt, p.Validity)).ToList(),
            q.SortBy);

        logger.LogInformation("Comparison of list {ListId}: {Stores} stores in {Radius} km, {Prices} prices, best total {Best}",
            id, units.Count, radius, lookup.Count, outcome.BestTotal);

        var message = outcome.BestTotal is null ? "Nenhuma loja do raio possui todos os itens da lista; veja as lojas com itens parciais." : null;
        return new ComparisonResponse(list.Id, list.Name, list.Items.Count, latitude.Value, longitude.Value, radius, q.SortBy, units.Count,
            outcome.BestTotal, outcome.MaxSavingsAmount, outcome.MaxSavingsPercent, message, outcome.Stores, now);
    }

    private async Task<ShoppingList> LoadAsync(Guid id, CancellationToken ct, bool track = true)
    {
        var q = db.ShoppingLists.AsQueryable();
        if (!track) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Lista de compras", id);
    }
}
