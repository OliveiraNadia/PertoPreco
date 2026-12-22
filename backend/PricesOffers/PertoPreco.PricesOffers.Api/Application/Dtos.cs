using System.ComponentModel.DataAnnotations;
using PertoPreco.PricesOffers.Api.Domain;

namespace PertoPreco.PricesOffers.Api.Application;

public sealed record PriceRequest
{
    [Required] public Guid ProductId { get; init; }
    [Required] public Guid UnitId { get; init; }
    /// <example>23.45</example>
    [Range(0.01, 100000)] public decimal Amount { get; init; }
    /// <summary>Regular (non-promotional) price. Required when IsOffer = true.</summary>
    [Range(0.01, 100000)] public decimal? RegularAmount { get; init; }
    public bool IsOffer { get; init; }
    [StringLength(120)] public string? OfferTitle { get; init; }
    public bool IsSponsored { get; init; }
    /// <summary>Defaults to now.</summary>
    public DateTimeOffset? ValidFrom { get; init; }
    /// <summary>Defaults to ValidFrom + 7 days (PR05).</summary>
    public DateTimeOffset? ValidUntil { get; init; }

    public PriceTerms ToTerms() => new(Amount, RegularAmount, IsOffer, OfferTitle, IsSponsored, ValidFrom, ValidUntil);
}

public sealed record ReviewRequest(bool Approve);

public sealed record PriceResponse(
    Guid Id, Guid ProductId, string ProductName, string ProductBrand, string Packaging, string Ean,
    Guid UnitId, string UnitName, Guid SupermarketId, string SupermarketName,
    decimal Amount, decimal? RegularAmount, decimal? DiscountPercent, bool IsOffer, string? OfferTitle, bool IsSponsored,
    DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, PriceStatus Status, PriceValidity Validity, string? ReviewReason,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record PriceHistoryResponse(Guid Id, PriceChangeType ChangeType, decimal Amount, decimal? RegularAmount, bool IsOffer,
    PriceStatus Status, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, DateTimeOffset ChangedAt);

public sealed record PriceQuery
{
    public Guid? ProductId { get; init; }
    public Guid? UnitId { get; init; }
    public PriceStatus? Status { get; init; }
    /// <summary>Only prices usable now (active, within validity, active product and unit).</summary>
    public bool OnlyCurrent { get; init; }
    public bool OffersOnly { get; init; }
}

/// <summary>Batch lookup used by the Shopping Lists service to compare a list.</summary>
public sealed record PriceLookupItem(Guid PriceId, Guid ProductId, Guid UnitId, decimal Amount, decimal? RegularAmount,
    bool IsOffer, bool IsSponsored, DateTimeOffset ValidUntil, DateTimeOffset UpdatedAt, PriceValidity Validity);

public sealed record ProductReferenceResponse(Guid ProductId, string Name, string Brand, string Ean, string Packaging, bool Active, DateTimeOffset LastEventAt);
public sealed record UnitReferenceResponse(Guid UnitId, Guid SupermarketId, string SupermarketName, string Name, string City,
    double? Latitude, double? Longitude, bool Active, DateTimeOffset LastEventAt);

public sealed record PriceEventPayload(Guid PriceId, Guid ProductId, string ProductName, Guid UnitId, string UnitName,
    string SupermarketName, decimal Amount, decimal? RegularAmount, bool IsOffer, string? OfferTitle, bool IsSponsored,
    DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, string Status, string? ReviewReason);

public static class Mapping
{
    public static PriceResponse ToResponse(this Price p, DateTimeOffset now) => new(
        p.Id, p.ProductId, p.Product?.Name ?? "", p.Product?.Brand ?? "", p.Product?.Packaging ?? "", p.Product?.Ean ?? "",
        p.UnitId, p.Unit?.Name ?? "", p.Unit?.SupermarketId ?? Guid.Empty, p.Unit?.SupermarketName ?? "",
        p.Amount, p.RegularAmount,
        p.IsOffer && p.RegularAmount is > 0 ? Math.Round((1 - p.Amount / p.RegularAmount.Value) * 100, 1) : null,
        p.IsOffer, p.OfferTitle, p.IsSponsored, p.ValidFrom, p.ValidUntil, p.Status, p.ValidityAt(now), p.ReviewReason,
        p.CreatedAt, p.UpdatedAt);

    public static PriceEventPayload ToEvent(this Price p) => new(
        p.Id, p.ProductId, p.Product?.Name ?? "", p.UnitId, p.Unit?.Name ?? "", p.Unit?.SupermarketName ?? "",
        p.Amount, p.RegularAmount, p.IsOffer, p.OfferTitle, p.IsSponsored, p.ValidFrom, p.ValidUntil, p.Status.ToString(), p.ReviewReason);
}
