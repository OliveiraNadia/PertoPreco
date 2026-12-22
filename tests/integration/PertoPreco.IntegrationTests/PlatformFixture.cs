using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.Notifications.Worker.Application;
using PertoPreco.ShoppingLists.Api.Infrastructure;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace PertoPreco.IntegrationTests;

/// <summary>
/// Starts real PostgreSQL and RabbitMQ containers (Testcontainers) and hosts the 4 microservices + notifier in-process.
/// Each service gets its own database (Database per Service). Shopping Lists calls the other services over
/// their in-memory HTTP servers, and every service exchanges events through the real broker.
/// The Teams webhook is replaced by a capturing HTTP handler (no external call).
/// </summary>
public sealed class PlatformFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3.13-management-alpine").WithUsername("test").WithPassword("test").Build();

    public static readonly JsonSerializerOptions Json = IntegrationEvent.JsonOptions;

    public WebApplicationFactory<Supermarkets.Api.SupermarketsApiMarker> Supermarkets { get; private set; } = null!;
    public WebApplicationFactory<Products.Api.ProductsApiMarker> Products { get; private set; } = null!;
    public WebApplicationFactory<PricesOffers.Api.PricesApiMarker> Prices { get; private set; } = null!;
    public WebApplicationFactory<ShoppingLists.Api.ShoppingListsApiMarker> ShoppingLists { get; private set; } = null!;
    public WebApplicationFactory<Notifications.Worker.NotificationsMarker> Notifications { get; private set; } = null!;
    public CapturingHandler Teams { get; } = new();
    public string PostgresConnection(string db) => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = db }.ConnectionString;
    public string RabbitHost => _rabbit.Hostname;
    public int RabbitPort => _rabbit.GetMappedPublicPort(5672);

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        await using (var conn = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await conn.OpenAsync();
            foreach (var db in new[] { "supermarkets_db", "products_db", "prices_db", "shoppinglists_db" })
                await new NpgsqlCommand($"CREATE DATABASE {db}", conn).ExecuteNonQueryAsync();
        }

        Supermarkets = Create<Supermarkets.Api.SupermarketsApiMarker>("supermarkets_db");
        Products = Create<Products.Api.ProductsApiMarker>("products_db");
        Prices = Create<PricesOffers.Api.PricesApiMarker>("prices_db");
        Notifications = Create<Notifications.Worker.NotificationsMarker>(null, b => b
            .UseSetting("Teams:WebhookUrl", "https://teams.test/webhook")
            .ConfigureTestServices(s => s.AddHttpClient<ITeamsNotifier, TeamsNotifier>().ConfigurePrimaryHttpMessageHandler(() => Teams)));
        // Force start so consumers bind before any event is published.
        _ = Supermarkets.Server; _ = Products.Server; _ = Prices.Server; _ = Notifications.Server;
        ShoppingLists = CreateShoppingLists(pricesHandler: null);
        _ = ShoppingLists.Server;
    }

    /// <summary>Shopping Lists wired to the in-memory servers of the other services (optionally with a failing Prices).</summary>
    public WebApplicationFactory<ShoppingLists.Api.ShoppingListsApiMarker> CreateShoppingLists(Func<HttpMessageHandler>? pricesHandler) =>
        Create<ShoppingLists.Api.ShoppingListsApiMarker>("shoppinglists_db", b => b
            .UseSetting("Services:Products", "http://products")
            .UseSetting("Services:Supermarkets", "http://supermarkets")
            .UseSetting("Services:Prices", "http://prices")
            .ConfigureTestServices(s =>
            {
                s.AddHttpClient<IProductsClient, ProductsClient>().ConfigurePrimaryHttpMessageHandler(() => Products.Server.CreateHandler());
                s.AddHttpClient<ISupermarketsClient, SupermarketsClient>().ConfigurePrimaryHttpMessageHandler(() => Supermarkets.Server.CreateHandler());
                s.AddHttpClient<IPricesClient, PricesClient>().ConfigurePrimaryHttpMessageHandler(pricesHandler ?? (() => Prices.Server.CreateHandler()));
            }));

    private WebApplicationFactory<T> Create<T>(string? database, Action<IWebHostBuilder>? configure = null) where T : class =>
        new WebApplicationFactory<T>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            if (database is not null) b.UseSetting("ConnectionStrings:Database", PostgresConnection(database));
            b.UseSetting("Database:SeedDemoData", "false");
            b.UseSetting("RabbitMq:Host", RabbitHost);
            b.UseSetting("RabbitMq:Port", RabbitPort.ToString());
            b.UseSetting("RabbitMq:User", "test");
            b.UseSetting("RabbitMq:Password", "test");
            b.UseSetting("RabbitMq:RetryDelayMs", "500");
            configure?.Invoke(b);
        });

    public async Task DisposeAsync()
    {
        foreach (var f in new IAsyncDisposable[] { ShoppingLists, Prices, Products, Supermarkets, Notifications }) await f.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
    }

    /// <summary>Polls until the condition holds (eventual consistency of the asynchronous flow).</summary>
    public static async Task<T> Eventually<T>(Func<Task<T?>> probe, string what, int timeoutSeconds = 20)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            var value = await probe();
            if (value is not null && value is not false) return value;
            await Task.Delay(250);
        }
        throw new TimeoutException($"Timed out waiting for: {what}");
    }
}

/// <summary>Fake Teams endpoint: records every webhook request.</summary>
public sealed class CapturingHandler : HttpMessageHandler
{
    public ConcurrentQueue<string> Bodies { get; } = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // Store the payload with unicode unescaped so assertions can match accented text.
        var raw = await request.Content!.ReadAsStringAsync(ct);
        Bodies.Enqueue(System.Text.Json.Nodes.JsonNode.Parse(raw)!.ToJsonString(new JsonSerializerOptions
        { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("1") };
    }
}

[CollectionDefinition(Name)]
public sealed class PlatformCollection : ICollectionFixture<PlatformFixture>
{
    public const string Name = "platform";
}

/// <summary>Valid, unique test data (CNPJ and EAN check digits).</summary>
public static class TestData
{
    private static int _seq = Random.Shared.Next(10_000, 90_000);

    public static string Cnpj()
    {
        var n = $"{Interlocked.Increment(ref _seq):D8}0001".Select(c => c - '0').ToList();
        foreach (var w in new[] { new[] { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 }, new[] { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 } })
        {
            var r = w.Select((x, i) => x * n[i]).Sum() % 11;
            n.Add(r < 2 ? 0 : 11 - r);
        }
        return string.Concat(n);
    }

    public static string Ean()
    {
        var b = $"7890{Interlocked.Increment(ref _seq):D8}";
        var sum = b.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return b + (10 - sum % 10) % 10;
    }

}

public static class HttpExtensions
{
    public static async Task<T> ReadAs<T>(this HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<T>(PlatformFixture.Json))!;

    public static async Task<HttpResponseMessage> EnsureStatus(this HttpResponseMessage r, HttpStatusCode expected)
    {
        if (r.StatusCode != expected)
            throw new Xunit.Sdk.XunitException($"Expected {(int)expected} but got {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return r;
    }
}
