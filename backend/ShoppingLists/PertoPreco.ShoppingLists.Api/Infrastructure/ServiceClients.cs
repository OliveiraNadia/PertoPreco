using System.Net;
using System.Net.Http.Json;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Messaging;

namespace PertoPreco.ShoppingLists.Api.Infrastructure;

public sealed record ProductDto(Guid Id, string Name, string Brand, string Ean, string Packaging, string Status);
public sealed record UnitDto(Guid Id, Guid SupermarketId, string SupermarketName, string Name, string Address, string City,
    double? Latitude, double? Longitude, string Status, double? DistanceKm);
public sealed record PriceLookupDto(Guid PriceId, Guid ProductId, Guid UnitId, decimal Amount, decimal? RegularAmount, bool IsOffer,
    bool IsSponsored, DateTimeOffset ValidUntil, DateTimeOffset UpdatedAt, string Validity);

/// <summary>Synchronous REST client of the Product Catalogue service.</summary>
public interface IProductsClient { Task<ProductDto?> GetAsync(Guid productId, CancellationToken ct); }

/// <summary>Synchronous REST client of the Supermarkets service.</summary>
public interface ISupermarketsClient { Task<IReadOnlyList<UnitDto>> FindActiveUnitsAsync(double latitude, double longitude, double radiusKm, CancellationToken ct); }

/// <summary>Synchronous REST client of the Prices &amp; Offers service.</summary>
public interface IPricesClient { Task<IReadOnlyList<PriceLookupDto>> LookupAsync(IEnumerable<Guid> productIds, IEnumerable<Guid> unitIds, CancellationToken ct); }

internal static class HttpCall
{
    public static async Task<T?> SendAsync<T>(HttpClient http, string dependency, string url, CancellationToken ct, bool notFoundIsNull = false)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException
                                       or Polly.CircuitBreaker.BrokenCircuitException && !ct.IsCancellationRequested)
        {
            throw new DependencyUnavailableException(dependency, "Tente novamente em instantes.");
        }
        using (response)
        {
            if (notFoundIsNull && response.StatusCode == HttpStatusCode.NotFound) return default;
            if (!response.IsSuccessStatusCode)
                throw new DependencyUnavailableException(dependency, $"Resposta HTTP {(int)response.StatusCode}.");
            return await response.Content.ReadFromJsonAsync<T>(IntegrationEvent.JsonOptions, ct);
        }
    }
}

public sealed class ProductsClient(HttpClient http) : IProductsClient
{
    public Task<ProductDto?> GetAsync(Guid productId, CancellationToken ct) =>
        HttpCall.SendAsync<ProductDto>(http, "Catálogo de Produtos", $"/api/products/{productId}", ct, notFoundIsNull: true);
}

public sealed class SupermarketsClient(HttpClient http) : ISupermarketsClient
{
    public async Task<IReadOnlyList<UnitDto>> FindActiveUnitsAsync(double latitude, double longitude, double radiusKm, CancellationToken ct) =>
        await HttpCall.SendAsync<List<UnitDto>>(http, "Supermercados",
            FormattableString.Invariant($"/api/units?latitude={latitude}&longitude={longitude}&radiusKm={radiusKm}&status=Active"), ct) ?? [];
}

public sealed class PricesClient(HttpClient http) : IPricesClient
{
    public async Task<IReadOnlyList<PriceLookupDto>> LookupAsync(IEnumerable<Guid> productIds, IEnumerable<Guid> unitIds, CancellationToken ct)
    {
        var query = string.Join("&", productIds.Select(p => $"productIds={p}").Concat(unitIds.Select(u => $"unitIds={u}")));
        return await HttpCall.SendAsync<List<PriceLookupDto>>(http, "Preços e Ofertas", $"/api/prices/lookup?{query}", ct) ?? [];
    }
}
