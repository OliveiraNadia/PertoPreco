using PertoPreco.ShoppingLists.Api.Domain;

namespace PertoPreco.UnitTests;

/// <summary>F06 / F07 — list total, ranking, tie-break, missing/expired items and savings (CT08, CT09, CT10).</summary>
public class ComparisonCalculatorTests
{
    private static readonly Guid Arroz = Guid.NewGuid(), Feijao = Guid.NewGuid(), Leite = Guid.NewGuid();
    private static readonly DateTimeOffset Updated = DateTimeOffset.UtcNow;

    private static CandidateStore Store(string name, double km) => new(Guid.NewGuid(), Guid.NewGuid(), name, name, "Rua X", km);
    private static CandidatePrice P(CandidateStore s, Guid product, decimal amount, string validity = "Current") =>
        new(product, s.UnitId, amount, null, false, false, Updated, validity);

    [Fact]
    public void CT08_lowest_total_wins_and_savings_are_shown_against_the_most_expensive()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "5 kg", 2), new ComparisonListItem(Feijao, "Feijão", "1 kg", 1) };
        var a = Store("Supermercado A", 2.0);
        var b = Store("Supermercado B", 1.0);
        // A: 2 × 19,95 + 7,00 = 46,90 · B: 2 × 20,99 + 8,00 = 49,98
        var prices = new[] { P(a, Arroz, 19.95m), P(a, Feijao, 7.00m), P(b, Arroz, 20.99m), P(b, Feijao, 8.00m) };

        var result = ComparisonCalculator.Compare(items, [a, b], prices, ComparisonSort.Total);

        result.Stores[0].SupermarketName.Should().Be("Supermercado A");
        result.Stores[0].Total.Should().Be(46.90m);
        result.Stores[1].Total.Should().Be(49.98m);
        result.Stores[0].SavingsAmount.Should().Be(3.08m);
        result.Stores[0].SavingsPercent.Should().Be(6.2m);
        result.MaxSavingsAmount.Should().Be(3.08m);
    }

    [Fact]
    public void CT09_tie_on_total_is_broken_by_smaller_distance()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "5 kg", 1) };
        var a = Store("Supermercado A", 2.0);
        var b = Store("Supermercado B", 1.1);
        var result = ComparisonCalculator.Compare(items, [a, b], [P(a, Arroz, 46.90m), P(b, Arroz, 46.90m)], ComparisonSort.Total);
        result.Stores.Select(s => s.SupermarketName).Should().Equal("Supermercado B", "Supermercado A");
    }

    [Fact]
    public void CT10_expired_price_is_flagged_and_store_shows_x_of_y_items()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1), new ComparisonListItem(Feijao, "Feijão", "", 1), new ComparisonListItem(Leite, "Leite", "", 1) };
        var c = Store("Supermercado C", 1);
        var result = ComparisonCalculator.Compare(items, [c], [P(c, Arroz, 10), P(c, Feijao, 5), P(c, Leite, 4, "Expired")], ComparisonSort.Total);

        var store = result.Stores.Single();
        store.IsComplete.Should().BeFalse();
        store.AvailabilityLabel.Should().Be("2 de 3 itens");
        store.Total.Should().Be(15);
        store.Items.Single(i => i.ProductId == Leite).Status.Should().Be(ItemPriceStatus.Expired);
        store.SavingsAmount.Should().BeNull();
    }

    [Fact]
    public void Missing_and_under_review_prices_are_left_out_of_the_total()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1), new ComparisonListItem(Feijao, "Feijão", "", 1) };
        var s = Store("S", 1);
        var result = ComparisonCalculator.Compare(items, [s], [P(s, Arroz, 1, "UnderReview")], ComparisonSort.Total);
        var store = result.Stores.Single();
        store.Total.Should().Be(0);
        store.Items.Select(i => i.Status).Should().Equal(ItemPriceStatus.UnderReview, ItemPriceStatus.Missing);
    }

    [Fact]
    public void Complete_stores_rank_before_incomplete_ones_even_if_cheaper()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1), new ComparisonListItem(Feijao, "Feijão", "", 1) };
        var complete = Store("Completa", 3);
        var partial = Store("Parcial", 0.5);
        var result = ComparisonCalculator.Compare(items, [partial, complete],
            [P(complete, Arroz, 20), P(complete, Feijao, 8), P(partial, Arroz, 1)], ComparisonSort.Total);
        result.Stores.Select(s => s.SupermarketName).Should().Equal("Completa", "Parcial");
        result.BestTotal.Should().Be(28);
    }

    [Fact]
    public void Sort_by_distance_orders_complete_stores_by_km()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1) };
        var near = Store("Perto", 0.5);
        var far = Store("Longe", 4);
        var result = ComparisonCalculator.Compare(items, [far, near], [P(far, Arroz, 10), P(near, Arroz, 12)], ComparisonSort.Distance);
        result.Stores.Select(s => s.SupermarketName).Should().Equal("Perto", "Longe");
    }

    [Fact]
    public void Cost_benefit_is_total_times_distance_lowest_first()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1) };
        var a = Store("A", 1.0); // 100 × 1,0 = 100
        var b = Store("B", 4.0); // 90 × 4,0 = 360
        var result = ComparisonCalculator.Compare(items, [b, a], [P(a, Arroz, 100), P(b, Arroz, 90)], ComparisonSort.CostBenefit);
        result.Stores[0].SupermarketName.Should().Be("A");
        result.Stores[0].CostBenefitScore.Should().Be(100);
    }

    [Fact]
    public void Top_three_complete_stores_are_highlighted()
    {
        var items = new[] { new ComparisonListItem(Arroz, "Arroz", "", 1) };
        var stores = Enumerable.Range(1, 5).Select(i => Store($"S{i}", i)).ToList();
        var prices = stores.Select((s, i) => P(s, Arroz, 10 + i)).ToList();
        var result = ComparisonCalculator.Compare(items, stores, prices, ComparisonSort.Total);
        result.Stores.Count(s => s.IsHighlighted).Should().Be(3);
        result.Stores.Take(3).Should().OnlyContain(s => s.IsHighlighted);
        result.Stores.Select(s => s.Rank).Should().Equal(1, 2, 3, 4, 5);
    }

    [Fact]
    public void Quantity_multiplies_unit_price_and_cheapest_current_price_is_used()
    {
        var items = new[] { new ComparisonListItem(Leite, "Leite", "1 L", 6) };
        var s = Store("S", 1);
        var result = ComparisonCalculator.Compare(items, [s], [P(s, Leite, 5.19m), P(s, Leite, 4.99m)], ComparisonSort.Total);
        result.Stores.Single().Total.Should().Be(29.94m);
    }

    [Fact]
    public void Empty_list_or_no_stores_returns_empty_result()
    {
        ComparisonCalculator.Compare([], [Store("S", 1)], [], ComparisonSort.Total).Stores.Should().BeEmpty();
        ComparisonCalculator.Compare([new ComparisonListItem(Arroz, "A", "", 1)], [], [], ComparisonSort.Total).Stores.Should().BeEmpty();
    }
}
