using System.ComponentModel.DataAnnotations;
using PertoPreco.ShoppingLists.Api.Domain;

namespace PertoPreco.ShoppingLists.Api.Application;

public sealed record ShoppingListRequest
{
    /// <example>Compra do mês</example>
    [Required, StringLength(100, MinimumLength = 2)] public string Name { get; init; } = "";
    [StringLength(100)] public string? OwnerName { get; init; }
    /// <example>-23.5614</example>
    [Range(-90, 90)] public double? Latitude { get; init; }
    /// <example>-46.6559</example>
    [Range(-180, 180)] public double? Longitude { get; init; }
    /// <example>5</example>
    public double? RadiusKm { get; init; }
}

public sealed record AddItemRequest([Required] Guid ProductId, [Range(1, 99)] int Quantity = 1);

public sealed record UpdateItemRequest([Range(1, 99)] int Quantity);

public sealed record ItemResponse(Guid Id, Guid ProductId, string ProductName, string Brand, string Packaging, bool ProductActive, int Quantity, DateTimeOffset AddedAt);

public sealed record ShoppingListResponse(Guid Id, string Name, string? OwnerName, double? Latitude, double? Longitude, double RadiusKm,
    int ItemsCount, int TotalQuantity, IReadOnlyList<ItemResponse> Items, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record ComparisonQuery
{
    /// <summary>Overrides the list location. Example: -23.5614</summary>
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    /// <summary>1–20 km; defaults to the list radius.</summary>
    public double? RadiusKm { get; init; }
    public ComparisonSort SortBy { get; init; } = ComparisonSort.Total;
}

public sealed record ComparisonResponse(
    Guid ShoppingListId, string ShoppingListName, int ItemsCount, double Latitude, double Longitude, double RadiusKm,
    ComparisonSort SortBy, int StoresInRadius, decimal? BestTotal, decimal? MaxSavingsAmount, decimal? MaxSavingsPercent,
    string? Message, IReadOnlyList<StoreResult> Stores, DateTimeOffset GeneratedAt);

public static class Mapping
{
    public static ShoppingListResponse ToResponse(this ShoppingList l) => new(
        l.Id, l.Name, l.OwnerName, l.Latitude, l.Longitude, l.RadiusKm, l.Items.Count, l.Items.Sum(i => i.Quantity),
        l.Items.OrderBy(i => i.AddedAt).Select(i => new ItemResponse(i.Id, i.ProductId, i.ProductName, i.Brand, i.Packaging, i.ProductActive, i.Quantity, i.AddedAt)).ToList(),
        l.CreatedAt, l.UpdatedAt);
}
