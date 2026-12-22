using System.ComponentModel.DataAnnotations;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.Supermarkets.Api.Application;

public sealed record SupermarketRequest
{
    /// <example>Mercado Bom Preço</example>
    [Required, StringLength(120, MinimumLength = 2)] public string Name { get; init; } = "";
    /// <example>11.222.333/0001-81</example>
    [Required, StringLength(18, MinimumLength = 14)] public string Cnpj { get; init; } = "";
    [EmailAddress, StringLength(160)] public string? Email { get; init; }
    [StringLength(30)] public string? Phone { get; init; }
    /// <summary>Only used on update. Inactive = logical delete.</summary>
    public SupermarketStatus Status { get; init; } = SupermarketStatus.Active;
}

public sealed record UnitRequest
{
    [Required, StringLength(120, MinimumLength = 2)] public string Name { get; init; } = "";
    [Required, StringLength(200, MinimumLength = 5)] public string Address { get; init; } = "";
    [Required, StringLength(100)] public string City { get; init; } = "";
    /// <example>SP</example>
    [Required, StringLength(2, MinimumLength = 2)] public string State { get; init; } = "";
    /// <example>01310-200</example>
    [Required, StringLength(9, MinimumLength = 8)] public string ZipCode { get; init; } = "";
    [Range(-90, 90)] public double? Latitude { get; init; }
    [Range(-180, 180)] public double? Longitude { get; init; }
    [StringLength(120)] public string? OpeningHours { get; init; }
}

public sealed record UnitStatusRequest([Required] UnitStatus Status);

public sealed record UnitResponse(
    Guid Id, Guid SupermarketId, string SupermarketName, string Name, string Address, string City, string State,
    string ZipCode, double? Latitude, double? Longitude, string? OpeningHours, UnitStatus Status,
    double? DistanceKm, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SupermarketResponse(
    Guid Id, string Name, string Cnpj, string? Email, string? Phone, SupermarketStatus Status,
    int UnitsCount, int ActiveUnitsCount, IReadOnlyList<UnitResponse> Units,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record UnitQuery
{
    /// <summary>Consumer latitude. With longitude and radius, filters and sorts by straight-line distance.</summary>
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    /// <summary>Search radius in km (1–20, default 5) — US03.</summary>
    public double? RadiusKm { get; init; }
    public UnitStatus? Status { get; init; }
    public Guid? SupermarketId { get; init; }
}

/// <summary>Event payloads (published language).</summary>
public sealed record SupermarketEventPayload(Guid SupermarketId, string Name, string Cnpj, string Status);
public sealed record UnitEventPayload(Guid UnitId, Guid SupermarketId, string SupermarketName, string Name, string City,
    double? Latitude, double? Longitude, string Status, bool SupermarketActive);

public static class Mapping
{
    public static UnitResponse ToResponse(this StoreUnit u, string supermarketName, double? distance = null) =>
        new(u.Id, u.SupermarketId, supermarketName, u.Name, u.Address, u.City, u.State, u.ZipCode, u.Latitude, u.Longitude,
            u.OpeningHours, u.Status, distance is null ? null : Math.Round(distance.Value, 1), u.CreatedAt, u.UpdatedAt);

    public static SupermarketResponse ToResponse(this Supermarket s) =>
        new(s.Id, s.Name, Cnpj.Format(s.Cnpj), s.Email, s.Phone, s.Status, s.Units.Count,
            s.Units.Count(u => u.Status == UnitStatus.Active),
            s.Units.OrderBy(u => u.Name).Select(u => u.ToResponse(s.Name)).ToList(), s.CreatedAt, s.UpdatedAt);

    public static SupermarketEventPayload ToEvent(Supermarket s) => new(s.Id, s.Name, Cnpj.Format(s.Cnpj), s.Status.ToString());

    public static UnitEventPayload ToEvent(StoreUnit u, Supermarket s) =>
        new(u.Id, s.Id, s.Name, u.Name, u.City, u.Latitude, u.Longitude, u.Status.ToString(), s.Status == SupermarketStatus.Active);
}
