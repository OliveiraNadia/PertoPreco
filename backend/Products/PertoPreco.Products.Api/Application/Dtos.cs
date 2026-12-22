using System.ComponentModel.DataAnnotations;
using PertoPreco.Products.Api.Domain;

namespace PertoPreco.Products.Api.Application;

public sealed record ProductRequest
{
    /// <example>Arroz Branco Tipo 1</example>
    [Required, StringLength(150, MinimumLength = 2)] public string Name { get; init; } = "";
    /// <example>Grão Nobre</example>
    [Required, StringLength(80, MinimumLength = 1)] public string Brand { get; init; } = "";
    /// <example>7899100000019</example>
    [Required, StringLength(14, MinimumLength = 8)] public string Ean { get; init; } = "";
    [Required] public Guid CategoryId { get; init; }
    /// <example>5</example>
    [Range(0.001, 100000)] public decimal PackageSize { get; init; }
    /// <example>kg</example>
    public PackageUnit PackageUnit { get; init; } = PackageUnit.un;
    [StringLength(500)] public string? Description { get; init; }
    /// <summary>Only used on update. Inactive = logical delete.</summary>
    public ProductStatus Status { get; init; } = ProductStatus.Active;
}

public sealed record CategoryRequest([Required, StringLength(80, MinimumLength = 2)] string Name);

public sealed record CategoryResponse(Guid Id, string Name, int ProductsCount);

public sealed record ProductResponse(
    Guid Id, string Name, string Brand, string Ean, Guid CategoryId, string CategoryName,
    decimal PackageSize, PackageUnit PackageUnit, string Packaging, string? Description, ProductStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record ProductQuery
{
    /// <summary>Matches name, brand or EAN (US04).</summary>
    public string? Search { get; init; }
    public Guid? CategoryId { get; init; }
    public ProductStatus? Status { get; init; }
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
    [Range(1, 200)] public int PageSize { get; init; } = 50;
}

public sealed record ProductEventPayload(Guid ProductId, string Name, string Brand, string Ean, string CategoryName,
    string Packaging, string Status);

public static class Mapping
{
    public static ProductResponse ToResponse(this Product p) =>
        new(p.Id, p.Name, p.Brand, p.Ean, p.CategoryId, p.Category?.Name ?? "", p.PackageSize, p.PackageUnit,
            p.Packaging, p.Description, p.Status, p.CreatedAt, p.UpdatedAt);

    public static ProductEventPayload ToEvent(Product p, string categoryName) =>
        new(p.Id, p.Name, p.Brand, p.Ean, categoryName, p.Packaging, p.Status.ToString());
}
