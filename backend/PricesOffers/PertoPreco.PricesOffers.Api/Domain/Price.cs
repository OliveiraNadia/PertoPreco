using PertoPreco.BuildingBlocks.Errors;

namespace PertoPreco.PricesOffers.Api.Domain;

public enum PriceStatus { Active, UnderReview, Inactive }

/// <summary>How a price can be used at a given moment (US05).</summary>
public enum PriceValidity { Current, Scheduled, Expired, UnderReview, Inactive }

public enum PriceChangeType { Created, Updated, Deactivated, Approved, Rejected }

/// <summary>Current price of one product in one store unit, including offer data (F05, F08, F10).</summary>
public sealed class Price
{
    private Price() { }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public ProductReference? Product { get; private set; }
    public Guid UnitId { get; private set; }
    public UnitReference? Unit { get; private set; }
    public decimal Amount { get; private set; }
    public decimal? RegularAmount { get; private set; }
    public bool IsOffer { get; private set; }
    public string? OfferTitle { get; private set; }
    public bool IsSponsored { get; private set; }
    public DateTimeOffset ValidFrom { get; private set; }
    public DateTimeOffset ValidUntil { get; private set; }
    public PriceStatus Status { get; private set; }
    public string? ReviewReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<PriceHistory> History { get; private set; } = [];

    public static Price Create(Guid productId, Guid unitId, PriceTerms terms, decimal? regionalAverage, DateTimeOffset now, Guid? id = null)
    {
        var price = new Price { Id = id ?? Guid.NewGuid(), ProductId = productId, UnitId = unitId, CreatedAt = now };
        price.Apply(terms, regionalAverage, now);
        price.Record(PriceChangeType.Created, now);
        return price;
    }

    public void Update(PriceTerms terms, decimal? regionalAverage, DateTimeOffset now)
    {
        if (Status == PriceStatus.Inactive)
            throw new DomainValidationException(nameof(Status), "Preço inativo não pode ser alterado; cadastre um novo preço.");
        Apply(terms, regionalAverage, now);
        Record(PriceChangeType.Updated, now);
    }

    public void Deactivate(DateTimeOffset now)
    {
        if (Status == PriceStatus.Inactive) return;
        Status = PriceStatus.Inactive;
        UpdatedAt = now;
        Record(PriceChangeType.Deactivated, now);
    }

    /// <summary>Administrator decision on a discrepant price (US11).</summary>
    public void Review(bool approve, DateTimeOffset now)
    {
        if (Status != PriceStatus.UnderReview)
            throw new DomainValidationException(nameof(Status), "Somente preços em revisão podem ser aprovados ou rejeitados.");
        Status = approve ? PriceStatus.Active : PriceStatus.Inactive;
        ReviewReason = approve ? null : ReviewReason;
        UpdatedAt = now;
        Record(approve ? PriceChangeType.Approved : PriceChangeType.Rejected, now);
    }

    public PriceValidity ValidityAt(DateTimeOffset now) => Status switch
    {
        PriceStatus.Inactive => PriceValidity.Inactive,
        PriceStatus.UnderReview => PriceValidity.UnderReview,
        _ when now < ValidFrom => PriceValidity.Scheduled,
        _ when now > ValidUntil => PriceValidity.Expired,
        _ => PriceValidity.Current
    };

    private void Apply(PriceTerms terms, decimal? regionalAverage, DateTimeOffset now)
    {
        var (validFrom, validUntil) = PricingPolicy.ResolveValidity(terms.ValidFrom, terms.ValidUntil, now);
        PricingPolicy.EnsureValidAmounts(terms.Amount, terms.RegularAmount, terms.IsOffer);

        Amount = decimal.Round(terms.Amount, 2);
        IsOffer = terms.IsOffer;
        RegularAmount = terms.IsOffer ? decimal.Round(terms.RegularAmount!.Value, 2) : null;
        OfferTitle = terms.IsOffer ? (string.IsNullOrWhiteSpace(terms.OfferTitle) ? "Oferta" : terms.OfferTitle.Trim()) : null;
        IsSponsored = terms.IsOffer && terms.IsSponsored;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        UpdatedAt = now;

        if (PricingPolicy.IsDiscrepant(Amount, regionalAverage))
        {
            Status = PriceStatus.UnderReview;
            ReviewReason = $"Variação acima de {PricingPolicy.DiscrepancyThreshold * 100:0}% da média regional (R$ {regionalAverage!.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')}).";
        }
        else
        {
            Status = PriceStatus.Active;
            ReviewReason = null;
        }
    }

    private void Record(PriceChangeType type, DateTimeOffset now) => History.Add(new PriceHistory
    {
        Id = Guid.NewGuid(),
        PriceId = Id,
        ChangeType = type,
        Amount = Amount,
        RegularAmount = RegularAmount,
        IsOffer = IsOffer,
        Status = Status,
        ValidFrom = ValidFrom,
        ValidUntil = ValidUntil,
        ChangedAt = now
    });
}

public sealed record PriceTerms(decimal Amount, decimal? RegularAmount, bool IsOffer, string? OfferTitle, bool IsSponsored,
    DateTimeOffset? ValidFrom, DateTimeOffset? ValidUntil);

/// <summary>Immutable audit trail of every price change (US10).</summary>
public sealed class PriceHistory
{
    public Guid Id { get; set; }
    public Guid PriceId { get; set; }
    public PriceChangeType ChangeType { get; set; }
    public decimal Amount { get; set; }
    public decimal? RegularAmount { get; set; }
    public bool IsOffer { get; set; }
    public PriceStatus Status { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>Business rules of the price publication (PR05, US10, US11).</summary>
public static class PricingPolicy
{
    public const int DefaultValidityDays = 7;
    public const decimal DiscrepancyThreshold = 0.5m;
    public const decimal MaxAmount = 100_000m;

    public static (DateTimeOffset From, DateTimeOffset Until) ResolveValidity(DateTimeOffset? from, DateTimeOffset? until, DateTimeOffset now)
    {
        var validFrom = from ?? now;
        var validUntil = until ?? validFrom.AddDays(DefaultValidityDays);
        if (validUntil <= validFrom)
            throw new DomainValidationException("ValidUntil", "A data final da validade deve ser posterior à data inicial.");
        return (validFrom, validUntil);
    }

    public static void EnsureValidAmounts(decimal amount, decimal? regularAmount, bool isOffer)
    {
        if (amount <= 0) throw new DomainValidationException("Amount", "O preço deve ser maior que zero.");
        if (amount > MaxAmount) throw new DomainValidationException("Amount", "Preço acima do limite permitido.");
        if (isOffer && (regularAmount is null || regularAmount <= amount))
            throw new DomainValidationException("RegularAmount", "Em uma oferta, o preço normal deve ser maior que o preço promocional.");
    }

    /// <summary>A price deviating more than 50% from the regional average goes to review (US11 / CT15).</summary>
    public static bool IsDiscrepant(decimal amount, decimal? regionalAverage) =>
        regionalAverage is > 0 && Math.Abs(amount - regionalAverage.Value) / regionalAverage.Value > DiscrepancyThreshold;
}
