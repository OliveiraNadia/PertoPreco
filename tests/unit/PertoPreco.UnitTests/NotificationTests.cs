using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.Notifications.Worker.Application;

namespace PertoPreco.UnitTests;

/// <summary>Teams webhook integration: filtering, idempotency, failure handling (Moq on ITeamsNotifier).</summary>
public class TeamsEventHandlerTests
{
    private readonly Mock<ITeamsNotifier> _notifier = new();
    private readonly DeliveryLog _log = new();
    private static readonly TeamsOptions Options = new() { WebhookUrl = "https://example.test/hook", Events = ["SupermarketCreated", "OfferPublished"] };

    private TeamsEventHandler Handler() => new(_notifier.Object, _log, Microsoft.Extensions.Options.Options.Create(Options), NullLogger<TeamsEventHandler>.Instance);

    private static IntegrationEvent Event(string type, object payload, string correlationId = "abc") =>
        IntegrationEvent.Create("supermarkets", type, payload, correlationId);

    [Fact]
    public async Task Configured_event_is_sent_to_teams_with_name_and_reference()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        _notifier.Setup(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync((true, 200, "ok"));

        await Handler().HandleAsync(Event("SupermarketCreated", new { name = "Mercado X", cnpj = "11.222.333/0001-81" }), default);

        _notifier.Verify(n => n.SendAsync(It.Is<TeamsMessage>(m => m.EventType == "SupermarketCreated" && m.Description.Contains("Mercado X")
            && m.Subject.Contains("Mercado X")), It.IsAny<CancellationToken>()), Times.Once);
        _log.Latest(1).Single().Status.Should().Be(DeliveryStatus.Sent);
    }

    [Fact]
    public async Task Event_not_in_the_list_is_skipped()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        await Handler().HandleAsync(Event("ProductUpdated", new { name = "X" }), default);
        _notifier.Verify(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        _log.Latest(1).Single().Status.Should().Be(DeliveryStatus.Skipped);
    }

    [Fact]
    public async Task Without_webhook_url_the_delivery_is_skipped_and_logged()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(false);
        await Handler().HandleAsync(Event("SupermarketCreated", new { name = "X" }), default);
        _notifier.Verify(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        _log.Latest(1).Single().Detail.Should().Contain("não configurado");
    }

    [Fact]
    public async Task Demo_seed_events_are_not_notified()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        await Handler().HandleAsync(Event("SupermarketCreated", new { name = "X" }, TeamsEventHandler.SeedCorrelationId), default);
        _notifier.Verify(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Duplicate_delivery_is_processed_once()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        _notifier.Setup(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync((true, 200, "ok"));
        var e = Event("SupermarketCreated", new { name = "X" });
        await Handler().HandleAsync(e, default);
        await Handler().HandleAsync(e, default);
        _notifier.Verify(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Transient_teams_failure_throws_so_the_broker_retries()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        _notifier.Setup(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync((false, 503, "unavailable"));
        var e = Event("SupermarketCreated", new { name = "X" });
        var act = () => Handler().HandleAsync(e, default);
        await act.Should().ThrowAsync<HttpRequestException>();
        _log.TryMarkSeen(e.EventId).Should().BeTrue("a failed delivery must be retried");
    }

    [Fact]
    public async Task Permanent_teams_failure_is_logged_without_retry()
    {
        _notifier.SetupGet(n => n.IsConfigured).Returns(true);
        _notifier.Setup(n => n.SendAsync(It.IsAny<TeamsMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync((false, 400, "bad payload"));
        await Handler().HandleAsync(Event("SupermarketCreated", new { name = "X" }), default);
        _log.Latest(1).Single().Status.Should().Be(DeliveryStatus.Failed);
    }
}

public class TeamsMessageBuilderTests
{
    [Fact]
    public void Offer_message_contains_prices_and_store()
    {
        var e = IntegrationEvent.Create("prices", "OfferPublished", new
        {
            productName = "Café",
            amount = 17.99m,
            regularAmount = 21.90m,
            offerTitle = "Promo",
            supermarketName = "Economia",
            unitName = "Consolação"
        }, "c1");
        var m = TeamsMessageBuilder.Build(e);
        m.Title.Should().Contain("Oferta publicada");
        m.Description.Should().Contain("R$ 17,99").And.Contain("R$ 21,90").And.Contain("Economia");
        m.OccurredAtBrasilia.Offset.Should().Be(TimeSpan.FromHours(-3));
    }

    [Fact]
    public void Adaptive_card_has_event_name_datetime_and_reference()
    {
        var m = new TeamsMessage("Título", "Descrição", "Produto: Arroz", new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.FromHours(-3)), "ProductCreated", "c1");
        var json = JsonSerializer.Serialize(TeamsMessageBuilder.ToAdaptiveCard(m));
        json.Should().Contain("application/vnd.microsoft.card.adaptive").And.Contain("ProductCreated")
            .And.Contain("21/12/2026 10:00:00").And.Contain("Produto: Arroz");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("http://insecure.test/hook", false)]
    [InlineData("https://prod.westus.logic.azure.com/workflows/x", true)]
    public void Webhook_must_be_an_https_url(string url, bool configured) =>
        new TeamsOptions { WebhookUrl = url }.IsConfigured.Should().Be(configured);
}
