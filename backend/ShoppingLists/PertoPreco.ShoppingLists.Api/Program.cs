using Microsoft.Extensions.Http.Resilience;
using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.ShoppingLists.Api.Application;
using PertoPreco.ShoppingLists.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("Listas de Compras", "Listas do consumidor e comparação do total da lista entre supermercados do raio (F04, F06, F07).")
       .AddServiceDatabase<ShoppingListsDbContext>()
       .AddMessaging()
       .AddOutbox<ShoppingListsDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IShoppingListService, ShoppingListService>();
builder.Services.AddEventConsumer<ProductEventsHandler>(MessagingTopology.ShoppingListsProducts);

// Synchronous REST integration: timeout, retry with backoff and circuit breaker per dependency.
void AddClient<TClient, TImpl>(string name) where TClient : class where TImpl : class, TClient =>
    builder.Services.AddHttpClient<TClient, TImpl>(c => c.BaseAddress = new Uri(builder.Configuration[$"Services:{name}"]
            ?? throw new InvalidOperationException($"Services:{name} is not configured.")))
        .AddHttpMessageHandler<CorrelationIdDelegatingHandler>()
        .AddStandardResilienceHandler(o =>
        {
            o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
            o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8);
            o.Retry.MaxRetryAttempts = 2;
            o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
        });
AddClient<IProductsClient, ProductsClient>("Products");
AddClient<ISupermarketsClient, SupermarketsClient>("Supermarkets");
AddClient<IPricesClient, PricesClient>("Prices");

var app = builder.Build();
app.UseServiceDefaults();
await app.MigrateAndSeedAsync<ShoppingListsDbContext>(DemoSeeder.SeedAsync);
app.Run();

namespace PertoPreco.ShoppingLists.Api
{
    /// <summary>Marker used by WebApplicationFactory in integration tests.</summary>
    public sealed class ShoppingListsApiMarker;
}
