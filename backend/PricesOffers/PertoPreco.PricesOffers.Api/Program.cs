using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.PricesOffers.Api.Application;
using PertoPreco.PricesOffers.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("Preços e Ofertas", "Publicação de preços e ofertas por unidade, validade, histórico e revisão de discrepâncias (F05, F08, F10, F11).")
       .AddServiceDatabase<PricesDbContext>()
       .AddMessaging()
       .AddOutbox<PricesDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPriceService, PriceService>();
builder.Services.AddScoped<ReferenceDataService>();
builder.Services.AddEventConsumer<ReferenceEventsHandler>(MessagingTopology.PricesReferences);

var app = builder.Build();
app.UseServiceDefaults();
await app.MigrateAndSeedAsync<PricesDbContext>(DemoSeeder.SeedAsync);
app.Run();

namespace PertoPreco.PricesOffers.Api
{
    /// <summary>Marker used by WebApplicationFactory in integration tests.</summary>
    public sealed class PricesApiMarker;
}
