using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.PricesOffers.Api.Domain;

namespace PertoPreco.UnitTests;

/// <summary>PR05, US05, US10, US11 / CT10, CT13, CT15 — price publication rules.</summary>
public class PricingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static PriceTerms Terms(decimal amount, DateTimeOffset? from = null, DateTimeOffset? until = null) =>
        new(amount, null, false, null, false, from, until);

    [Fact]
    public void Price_without_validity_is_valid_for_7_days()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10), null, Now);
        p.ValidFrom.Should().Be(Now);
        p.ValidUntil.Should().Be(Now.AddDays(7));
        p.ValidityAt(Now).Should().Be(PriceValidity.Current);
    }

    [Fact]
    public void Expired_price_is_reported_as_expired()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10), null, Now);
        p.ValidityAt(Now.AddDays(8)).Should().Be(PriceValidity.Expired);
    }

    [Fact]
    public void Future_price_is_scheduled()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10, Now.AddDays(2)), null, Now);
        p.ValidityAt(Now).Should().Be(PriceValidity.Scheduled);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Price_must_be_greater_than_zero(decimal amount)
    {
        var act = () => Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(amount), null, Now);
        act.Should().Throw<DomainValidationException>().WithMessage("O preço deve ser maior que zero.");
    }

    [Fact]
    public void Validity_end_must_be_after_start()
    {
        var act = () => Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10, Now, Now.AddHours(-1)), null, Now);
        act.Should().Throw<DomainValidationException>().Which.Errors.Should().ContainKey("ValidUntil");
    }

    [Fact]
    public void Offer_requires_regular_price_greater_than_promotional()
    {
        var act = () => Price.Create(Guid.NewGuid(), Guid.NewGuid(), new PriceTerms(10, 9, true, "Oferta", false, null, null), null, Now);
        act.Should().Throw<DomainValidationException>().Which.Errors.Should().ContainKey("RegularAmount");
    }

    [Fact]
    public void Sponsored_flag_only_applies_to_offers()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), new PriceTerms(10, null, false, null, true, null, null), null, Now);
        p.IsSponsored.Should().BeFalse();
    }

    [Fact]
    public void CT15_price_far_below_regional_average_goes_to_review()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(2.00m), regionalAverage: 20.00m, Now);
        p.Status.Should().Be(PriceStatus.UnderReview);
        p.ValidityAt(Now).Should().Be(PriceValidity.UnderReview);
        p.ReviewReason.Should().Contain("50%");
    }

    [Theory]
    [InlineData(10.00, 20.00, false)] // exactly 50% below: allowed
    [InlineData(30.00, 20.00, false)] // exactly 50% above: allowed
    [InlineData(30.01, 20.00, true)]
    [InlineData(9.99, 20.00, true)]
    [InlineData(5.00, null, false)]   // no reference average
    public void Discrepancy_threshold_is_50_percent(decimal amount, double? average, bool expected) =>
        PricingPolicy.IsDiscrepant(amount, (decimal?)average).Should().Be(expected);

    [Fact]
    public void Approving_a_reviewed_price_publishes_it_and_keeps_history()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(2.00m), 20.00m, Now);
        p.Review(approve: true, Now);
        p.Status.Should().Be(PriceStatus.Active);
        p.History.Select(h => h.ChangeType).Should().Equal(PriceChangeType.Created, PriceChangeType.Approved);
    }

    [Fact]
    public void Only_prices_under_review_can_be_reviewed()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10), null, Now);
        var act = () => p.Review(true, Now);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Updates_and_deactivation_are_recorded_in_history()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10), null, Now);
        p.Update(Terms(9.5m), null, Now.AddHours(1));
        p.Deactivate(Now.AddHours(2));
        p.History.Select(h => (h.ChangeType, h.Amount)).Should().Equal(
            (PriceChangeType.Created, 10m), (PriceChangeType.Updated, 9.5m), (PriceChangeType.Deactivated, 9.5m));
        p.ValidityAt(Now.AddHours(3)).Should().Be(PriceValidity.Inactive);
    }

    [Fact]
    public void Inactive_price_cannot_be_updated()
    {
        var p = Price.Create(Guid.NewGuid(), Guid.NewGuid(), Terms(10), null, Now);
        p.Deactivate(Now);
        var act = () => p.Update(Terms(11), null, Now);
        act.Should().Throw<DomainValidationException>();
    }
}
