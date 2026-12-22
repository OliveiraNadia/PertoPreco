namespace PertoPreco.ShoppingLists.Api.Domain;

public enum ComparisonSort { Total, Distance, CostBenefit }

public enum ItemPriceStatus { Available, Missing, Expired, UnderReview }

public sealed record ComparisonListItem(Guid ProductId, string ProductName, string Packaging, int Quantity);

public sealed record CandidateStore(Guid UnitId, Guid SupermarketId, string SupermarketName, string UnitName, string Address, double DistanceKm);

public sealed record CandidatePrice(Guid ProductId, Guid UnitId, decimal Amount, decimal? RegularAmount, bool IsOffer,
    bool IsSponsored, DateTimeOffset UpdatedAt, string Validity);

public sealed record StoreItemResult(Guid ProductId, string ProductName, string Packaging, int Quantity, decimal? UnitPrice,
    decimal? Subtotal, decimal? RegularPrice, bool IsOffer, ItemPriceStatus Status, DateTimeOffset? PriceUpdatedAt);

public sealed record StoreResult(
    int Rank, Guid UnitId, Guid SupermarketId, string SupermarketName, string UnitName, string Address, double DistanceKm,
    decimal Total, int ItemsAvailable, int ItemsTotal, bool IsComplete, string AvailabilityLabel, bool IsHighlighted,
    decimal? CostBenefitScore, decimal? SavingsAmount, decimal? SavingsPercent, IReadOnlyList<StoreItemResult> Items);

public sealed record ComparisonOutcome(IReadOnlyList<StoreResult> Stores, decimal? BestTotal, decimal? WorstCompleteTotal,
    decimal? MaxSavingsAmount, decimal? MaxSavingsPercent);

/// <summary>
/// Pure domain logic of the comparison (F06, F07, US06, US07):
/// total = Σ(current price × quantity); stores with the full list are ranked first;
/// default order is lowest total, ties broken by the smaller distance; savings are measured
/// against the most expensive complete store; the top 3 complete stores are highlighted.
/// </summary>
public static class ComparisonCalculator
{
    public const int HighlightCount = 3;

    public static ComparisonOutcome Compare(IReadOnlyList<ComparisonListItem> items, IReadOnlyList<CandidateStore> stores,
        IReadOnlyList<CandidatePrice> prices, ComparisonSort sort)
    {
        if (items.Count == 0 || stores.Count == 0) return new ComparisonOutcome([], null, null, null, null);

        var byKey = prices.GroupBy(p => (p.UnitId, p.ProductId)).ToDictionary(g => g.Key, g => g.ToList());

        var computed = stores.Select(store =>
        {
            var lines = items.Select(item => PriceLine(item, byKey.GetValueOrDefault((store.UnitId, item.ProductId)))).ToList();
            var available = lines.Count(l => l.Status == ItemPriceStatus.Available);
            var total = lines.Where(l => l.Subtotal is not null).Sum(l => l.Subtotal!.Value);
            return (Store: store, Lines: lines, Total: total, Available: available, Complete: available == items.Count);
        }).ToList();

        var ordered = (sort switch
        {
            ComparisonSort.Distance => computed.OrderByDescending(c => c.Complete).ThenBy(c => c.Store.DistanceKm).ThenBy(c => c.Total),
            ComparisonSort.CostBenefit => computed.OrderByDescending(c => c.Complete)
                .ThenBy(c => c.Total * (decimal)Math.Max(c.Store.DistanceKm, 0.1)).ThenBy(c => c.Total),
            _ => computed.OrderByDescending(c => c.Complete).ThenBy(c => c.Total).ThenBy(c => c.Store.DistanceKm)
        }).ThenByDescending(c => c.Available).ToList();

        // Incomplete stores are ordered among themselves by how many items they have, then by total.
        var complete = ordered.Where(c => c.Complete).ToList();
        var incomplete = ordered.Where(c => !c.Complete).OrderByDescending(c => c.Available).ThenBy(c => c.Total).ThenBy(c => c.Store.DistanceKm);
        var final = complete.Concat(incomplete).ToList();

        decimal? worst = complete.Count > 0 ? complete.Max(c => c.Total) : null;
        decimal? best = complete.Count > 0 ? complete.Min(c => c.Total) : null;

        var results = final.Select((c, index) =>
        {
            decimal? savings = c.Complete && worst is not null ? worst - c.Total : null;
            decimal? savingsPct = savings is not null && worst > 0 ? Math.Round(savings.Value / worst.Value * 100, 1) : null;
            return new StoreResult(
                Rank: index + 1,
                c.Store.UnitId, c.Store.SupermarketId, c.Store.SupermarketName, c.Store.UnitName, c.Store.Address,
                Math.Round(c.Store.DistanceKm, 1),
                Total: c.Total,
                ItemsAvailable: c.Available,
                ItemsTotal: items.Count,
                IsComplete: c.Complete,
                AvailabilityLabel: c.Complete ? "Lista completa" : $"{c.Available} de {items.Count} itens",
                IsHighlighted: c.Complete && complete.IndexOf(c) < HighlightCount,
                CostBenefitScore: c.Complete ? Math.Round(c.Total * (decimal)c.Store.DistanceKm, 2) : null,
                SavingsAmount: savings,
                SavingsPercent: savingsPct,
                Items: c.Lines);
        }).ToList();

        var maxSavings = best is not null && worst is not null ? worst - best : null;
        decimal? maxSavingsPct = maxSavings is not null && worst > 0 ? Math.Round(maxSavings.Value / worst.Value * 100, 1) : null;
        return new ComparisonOutcome(results, best, worst, maxSavings, maxSavingsPct);
    }

    private static StoreItemResult PriceLine(ComparisonListItem item, List<CandidatePrice>? candidates)
    {
        var current = candidates?.Where(p => p.Validity == "Current").MinBy(p => p.Amount);
        if (current is not null)
            return new StoreItemResult(item.ProductId, item.ProductName, item.Packaging, item.Quantity, current.Amount,
                current.Amount * item.Quantity, current.RegularAmount, current.IsOffer, ItemPriceStatus.Available, current.UpdatedAt);

        var status = candidates switch
        {
            { Count: > 0 } when candidates.Any(p => p.Validity == "Expired") => ItemPriceStatus.Expired,
            { Count: > 0 } when candidates.Any(p => p.Validity == "UnderReview") => ItemPriceStatus.UnderReview,
            _ => ItemPriceStatus.Missing
        };
        var stale = candidates?.FirstOrDefault();
        return new StoreItemResult(item.ProductId, item.ProductName, item.Packaging, item.Quantity,
            status == ItemPriceStatus.Expired ? stale?.Amount : null, null, null, false, status, stale?.UpdatedAt);
    }
}
