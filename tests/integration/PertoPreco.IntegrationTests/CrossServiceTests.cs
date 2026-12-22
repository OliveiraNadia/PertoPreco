using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.PricesOffers.Api.Application;
using PertoPreco.PricesOffers.Api.Domain;
using PertoPreco.PricesOffers.Api.Infrastructure;
using PertoPreco.Products.Api.Application;
using PertoPreco.ShoppingLists.Api.Application;
using PertoPreco.Supermarkets.Api.Application;
using RabbitMQ.Client;

namespace PertoPreco.IntegrationTests;

/// <summary>Builds data through the real APIs and waits for the asynchronous replication into Prices.</summary>
public sealed class Scenario(PlatformFixture p)
{
    public readonly HttpClient Supermarkets = p.Supermarkets.CreateClient();
    public readonly HttpClient Products = p.Products.CreateClient();
    public readonly HttpClient Prices = p.Prices.CreateClient();
    public readonly HttpClient Lists = p.ShoppingLists.CreateClient();

    public async Task<ProductResponse> ProductAsync(string name)
    {
        var cats = await (await Products.GetAsync("/api/categories")).ReadAs<List<CategoryResponse>>();
        var cat = cats.FirstOrDefault()?.Id ?? (await (await Products.PostAsJsonAsync("/api/categories", new { name = "Geral IT" })).ReadAs<CategoryResponse>()).Id;
        return await (await (await Products.PostAsJsonAsync("/api/products", new { name, brand = "IT", ean = TestData.Ean(), categoryId = cat, packageSize = 1, packageUnit = "kg" }))
            .EnsureStatus(HttpStatusCode.Created)).ReadAs<ProductResponse>();
    }

    /// <summary>Creates an approved unit at the given coordinates (Porto Alegre area, away from other tests).</summary>
    public async Task<(SupermarketResponse Supermarket, UnitResponse Unit)> UnitAsync(string name, double lat, double lng)
    {
        var s = await (await Supermarkets.PostAsJsonAsync("/api/supermarkets", new { name = $"Rede {name}", cnpj = TestData.Cnpj() })).ReadAs<SupermarketResponse>();
        var u = await (await Supermarkets.PostAsJsonAsync($"/api/supermarkets/{s.Id}/units", new
        {
            name,
            address = "Av. Teste, 1",
            city = "Porto Alegre",
            state = "RS",
            zipCode = "90010000",
            latitude = lat,
            longitude = lng
        })).ReadAs<UnitResponse>();
        u = await (await Supermarkets.PatchAsJsonAsync($"/api/units/{u.Id}/status", new { status = "Active" })).ReadAs<UnitResponse>();
        return (s, u);
    }

    public Task WaitForReferencesAsync(IEnumerable<Guid> productIds, IEnumerable<Guid> unitIds) =>
        PlatformFixture.Eventually(async () =>
        {
            var products = await (await Prices.GetAsync("/api/references/products?active=true")).ReadAs<List<ProductReferenceResponse>>();
            var units = await (await Prices.GetAsync("/api/references/units?active=true")).ReadAs<List<UnitReferenceResponse>>();
            return productIds.All(id => products.Any(p => p.ProductId == id)) && unitIds.All(id => units.Any(u => u.UnitId == id));
        }, "product/unit references replicated to Prices via RabbitMQ");

    public async Task<PriceResponse> PriceAsync(Guid productId, Guid unitId, decimal amount, object? extra = null)
    {
        var body = new Dictionary<string, object?> { ["productId"] = productId, ["unitId"] = unitId, ["amount"] = amount };
        if (extra is not null) foreach (var prop in extra.GetType().GetProperties()) body[prop.Name] = prop.GetValue(extra);
        return await (await (await Prices.PostAsJsonAsync("/api/prices", body)).EnsureStatus(HttpStatusCode.Created)).ReadAs<PriceResponse>();
    }
}

[Collection(PlatformCollection.Name)]
public class PricesAndEventsTests(PlatformFixture platform)
{
    private readonly Scenario _s = new(platform);

    [Fact]
    public async Task Price_crud_with_default_validity_history_offer_and_teams_notification()
    {
        var product = await _s.ProductAsync("Café Integração");
        var (_, unit) = await _s.UnitAsync("Loja Preço", -30.0346, -51.2177);
        await _s.WaitForReferencesAsync([product.Id], [unit.Id]);

        var price = await _s.PriceAsync(product.Id, unit.Id, 18.90m);
        price.Status.Should().Be(PriceStatus.Active);
        (price.ValidUntil - price.ValidFrom).Should().Be(TimeSpan.FromDays(7), "PR05: no validity means 7 days");

        var offer = await (await _s.Prices.PutAsJsonAsync($"/api/prices/{price.Id}", new
        {
            productId = product.Id,
            unitId = unit.Id,
            amount = 15.90m,
            regularAmount = 18.90m,
            isOffer = true,
            offerTitle = "Oferta IT",
            isSponsored = true
        })).ReadAs<PriceResponse>();
        offer.DiscountPercent.Should().Be(15.9m);

        var history = await (await _s.Prices.GetAsync($"/api/prices/{price.Id}/history")).ReadAs<List<PriceHistoryResponse>>();
        history.Select(h => h.ChangeType).Should().BeEquivalentTo([PriceChangeType.Updated, PriceChangeType.Created]);

        (await (await _s.Prices.GetAsync("/api/offers")).ReadAs<List<PriceResponse>>()).Should().Contain(o => o.Id == price.Id && o.IsSponsored);

        // Async → notifier → Teams webhook (captured)
        await PlatformFixture.Eventually(() => Task.FromResult<bool?>(platform.Teams.Bodies.Any(b => b.Contains("Oferta publicada") && b.Contains("Café Integração"))),
            "OfferPublished delivered to the Teams webhook");

        (await _s.Prices.DeleteAsync($"/api/prices/{price.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await (await _s.Prices.GetAsync($"/api/prices/{price.Id}")).ReadAs<PriceResponse>()).Status.Should().Be(PriceStatus.Inactive);
    }

    [Fact]
    public async Task Discrepant_price_goes_to_review_and_admin_can_approve()
    {
        var product = await _s.ProductAsync("Arroz Revisão");
        var (_, u1) = await _s.UnitAsync("Rev A", -30.04, -51.22);
        var (_, u2) = await _s.UnitAsync("Rev B", -30.05, -51.22);
        var (_, u3) = await _s.UnitAsync("Rev C", -30.06, -51.22);
        await _s.WaitForReferencesAsync([product.Id], [u1.Id, u2.Id, u3.Id]);
        await _s.PriceAsync(product.Id, u1.Id, 20m);
        await _s.PriceAsync(product.Id, u2.Id, 20m);

        var suspicious = await _s.PriceAsync(product.Id, u3.Id, 2m);
        suspicious.Status.Should().Be(PriceStatus.UnderReview);
        suspicious.ReviewReason.Should().Contain("50%");

        var lookup = await (await _s.Prices.GetAsync($"/api/prices/lookup?productIds={product.Id}")).ReadAs<List<PriceLookupItem>>();
        lookup.Single(l => l.UnitId == u3.Id).Validity.Should().Be(PriceValidity.UnderReview);

        var approved = await (await _s.Prices.PatchAsJsonAsync($"/api/prices/{suspicious.Id}/review", new { approve = true })).ReadAs<PriceResponse>();
        approved.Status.Should().Be(PriceStatus.Active);
    }

    [Fact]
    public async Task Prices_reject_unknown_references_and_hide_deactivated_supermarkets()
    {
        var unknown = await _s.Prices.PostAsJsonAsync("/api/prices", new { productId = Guid.NewGuid(), unitId = Guid.NewGuid(), amount = 5 });
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await unknown.ReadAs<ValidationProblemDetails>()).Errors.Should().ContainKey("ProductId");

        var product = await _s.ProductAsync("Feijão Suspenso");
        var (supermarket, unit) = await _s.UnitAsync("Loja Suspensa", -30.07, -51.22);
        await _s.WaitForReferencesAsync([product.Id], [unit.Id]);
        await _s.PriceAsync(product.Id, unit.Id, 8m);

        await _s.Supermarkets.DeleteAsync($"/api/supermarkets/{supermarket.Id}");
        await PlatformFixture.Eventually(async () =>
            (await (await _s.Prices.GetAsync($"/api/prices/lookup?productIds={product.Id}")).ReadAs<List<PriceLookupItem>>()).Count == 0,
            "prices of a deactivated supermarket leave the comparison (SupermarketDeactivated consumed)");
    }

    [Fact]
    public async Task Duplicate_event_is_processed_only_once()
    {
        var publisher = platform.Prices.Services.GetRequiredService<IEventPublisher>();
        var productId = Guid.NewGuid();
        var e = IntegrationEvent.Create(EventSources.Products, EventTypes.ProductCreated,
            new { productId, name = "Idempotente", brand = "IT", ean = TestData.Ean(), packaging = "1 un", status = "Active" }, "it-idempotency");
        await publisher.PublishAsync(e, default);
        await publisher.PublishAsync(e, default);

        using var scope = platform.Prices.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PricesDbContext>();
        await PlatformFixture.Eventually(async () => await db.ProductReferences.AsNoTracking().AnyAsync(p => p.ProductId == productId), "reference created");
        await Task.Delay(1500);
        (await db.ProcessedMessages.AsNoTracking().CountAsync(m => m.EventId == e.EventId)).Should().Be(1);
    }

    [Fact]
    public async Task Failing_event_is_retried_then_dead_lettered_and_a_critical_alert_reaches_teams()
    {
        var publisher = platform.Prices.Services.GetRequiredService<IEventPublisher>();
        // Name = null violates NOT NULL in the replica table → handler throws on every attempt.
        var e = IntegrationEvent.Create(EventSources.Products, EventTypes.ProductUpdated,
            new { productId = Guid.NewGuid(), name = (string?)null, brand = "IT", ean = "1", packaging = "", status = "Active" }, "it-dlq");
        await publisher.PublishAsync(e, default);

        await PlatformFixture.Eventually(() => Task.FromResult<bool?>(platform.Teams.Bodies.Any(b => b.Contains("Erro crítico") && b.Contains(e.EventId.ToString()))),
            "EventProcessingFailed alert delivered to Teams", timeoutSeconds: 30);

        var factory = new ConnectionFactory { HostName = platform.RabbitHost, Port = platform.RabbitPort, UserName = "test", Password = "test" };
        using var conn = factory.CreateConnection();
        using var channel = conn.CreateModel();
        BasicGetResult? dead = null;
        while ((dead = channel.BasicGet(MessagingTopology.PricesReferences.DeadLetterQueue, autoAck: true)) is not null)
        {
            var msg = JsonSerializer.Deserialize<IntegrationEvent>(dead.Body.Span, IntegrationEvent.JsonOptions)!;
            if (msg.EventId == e.EventId) break;
        }
        dead.Should().NotBeNull("the message must be in the DLQ");
        ((int)dead!.BasicProperties.Headers["x-retry-count"]).Should().Be(4, "1 attempt + 3 retries");
        Encoding.UTF8.GetString((byte[])dead.BasicProperties.Headers["x-last-error"]).Should().NotBeEmpty();
    }
}

[Collection(PlatformCollection.Name)]
public class ShoppingListsTests(PlatformFixture platform)
{
    private readonly Scenario _s = new(platform);

    [Fact]
    public async Task List_crud_with_items_validated_synchronously_in_the_catalogue()
    {
        var product = await _s.ProductAsync("Leite Lista");
        var list = await (await (await _s.Lists.PostAsJsonAsync("/api/shopping-lists", new { name = "Lista IT", latitude = -30.03, longitude = -51.22, radiusKm = 5 }))
            .EnsureStatus(HttpStatusCode.Created)).ReadAs<ShoppingListResponse>();

        list = await (await (await _s.Lists.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = product.Id, quantity = 2 }))
            .EnsureStatus(HttpStatusCode.OK)).ReadAs<ShoppingListResponse>();
        list.Items.Should().ContainSingle().Which.ProductName.Should().Be("Leite Lista");

        var item = list.Items[0];
        list = await (await _s.Lists.PutAsJsonAsync($"/api/shopping-lists/{list.Id}/items/{item.Id}", new { quantity = 6 })).ReadAs<ShoppingListResponse>();
        list.Items[0].Quantity.Should().Be(6);

        (await _s.Lists.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = Guid.NewGuid(), quantity = 1 }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "unknown product is rejected by the Catalogue");

        list = await (await _s.Lists.PutAsJsonAsync($"/api/shopping-lists/{list.Id}", new { name = "Lista IT renomeada", latitude = -30.03, longitude = -51.22, radiusKm = 8 })).ReadAs<ShoppingListResponse>();
        list.RadiusKm.Should().Be(8);

        list = await (await _s.Lists.DeleteAsync($"/api/shopping-lists/{list.Id}/items/{item.Id}")).ReadAs<ShoppingListResponse>();
        list.Items.Should().BeEmpty();

        (await _s.Lists.DeleteAsync($"/api/shopping-lists/{list.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _s.Lists.GetAsync($"/api/shopping-lists/{list.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Comparison_orchestrates_supermarkets_and_prices_and_ranks_stores()
    {
        var arroz = await _s.ProductAsync("Arroz Comparação");
        var feijao = await _s.ProductAsync("Feijão Comparação");
        // Isolated area (Recife) so that other tests' stores are out of the radius.
        var (_, a) = await _s.UnitAsync("Comparação A", -8.0476, -34.8770);
        var (_, b) = await _s.UnitAsync("Comparação B", -8.0576, -34.8770);
        var (_, c) = await _s.UnitAsync("Comparação C", -8.0500, -34.8800);
        await _s.WaitForReferencesAsync([arroz.Id, feijao.Id], [a.Id, b.Id, c.Id]);
        await _s.PriceAsync(arroz.Id, a.Id, 19.95m); await _s.PriceAsync(feijao.Id, a.Id, 7.00m);   // 2×19,95 + 7,00 = 46,90
        await _s.PriceAsync(arroz.Id, b.Id, 20.99m); await _s.PriceAsync(feijao.Id, b.Id, 8.00m);   // 49,98
        await _s.PriceAsync(arroz.Id, c.Id, 15.00m);                                                // incomplete

        var list = await (await _s.Lists.PostAsJsonAsync("/api/shopping-lists", new { name = "Comparação IT", latitude = -8.0476, longitude = -34.8770, radiusKm = 5 })).ReadAs<ShoppingListResponse>();
        await _s.Lists.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = arroz.Id, quantity = 2 });
        await _s.Lists.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = feijao.Id, quantity = 1 });

        var result = await (await (await _s.Lists.GetAsync($"/api/shopping-lists/{list.Id}/comparison")).EnsureStatus(HttpStatusCode.OK)).ReadAs<ComparisonResponse>();
        result.StoresInRadius.Should().Be(3);
        result.Stores.Select(s => s.UnitName).Should().Equal("Comparação A", "Comparação B", "Comparação C");
        result.Stores[0].Total.Should().Be(46.90m);
        result.Stores[0].SavingsAmount.Should().Be(3.08m);
        result.Stores[0].SavingsPercent.Should().Be(6.2m);
        result.Stores[2].AvailabilityLabel.Should().Be("1 de 2 itens");

        var tooSmall = await (await _s.Lists.GetAsync($"/api/shopping-lists/{list.Id}/comparison?latitude=-8.2&longitude=-34.9&radiusKm=1")).ReadAs<ComparisonResponse>();
        tooSmall.Stores.Should().BeEmpty();
        tooSmall.Message.Should().Contain("ampliar o raio");
    }

    [Fact]
    public async Task Product_update_event_refreshes_the_list_item_snapshot()
    {
        var product = await _s.ProductAsync("Nome Antigo");
        var list = await (await _s.Lists.PostAsJsonAsync("/api/shopping-lists", new { name = "Snapshot IT" })).ReadAs<ShoppingListResponse>();
        await _s.Lists.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = product.Id, quantity = 1 });

        await _s.Products.PutAsJsonAsync($"/api/products/{product.Id}", new
        {
            name = "Nome Novo",
            brand = product.Brand,
            ean = product.Ean,
            categoryId = product.CategoryId,
            packageSize = 1,
            packageUnit = "kg",
            status = "Active"
        });

        await PlatformFixture.Eventually(async () =>
            (await (await _s.Lists.GetAsync($"/api/shopping-lists/{list.Id}")).ReadAs<ShoppingListResponse>()).Items[0].ProductName == "Nome Novo",
            "ProductUpdated consumed by Shopping Lists");
    }

    [Fact]
    public async Task Comparison_returns_503_when_prices_service_is_down()
    {
        await using var failing = platform.CreateShoppingLists(() => new ThrowingHandler());
        var http = failing.CreateClient();
        var product = await _s.ProductAsync("Produto Falha");
        var (_, _) = await _s.UnitAsync("Loja Falha", -3.7319, -38.5267);
        var list = await (await http.PostAsJsonAsync("/api/shopping-lists", new { name = "Falha IT", latitude = -3.7319, longitude = -38.5267, radiusKm = 5 })).ReadAs<ShoppingListResponse>();
        await http.PostAsJsonAsync($"/api/shopping-lists/{list.Id}/items", new { productId = product.Id, quantity = 1 });

        var response = await http.GetAsync($"/api/shopping-lists/{list.Id}/comparison");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.ReadAs<ProblemDetails>()).Detail.Should().Contain("Preços e Ofertas");
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException("Connection refused (simulated)");
    }
}
