using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.Supermarkets.Api.Application;
using PertoPreco.Supermarkets.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("Supermercados", "Cadastro de redes parceiras, unidades, aprovação e busca por proximidade (F09, F03).")
       .AddServiceDatabase<SupermarketsDbContext>()
       .AddMessaging()
       .AddOutbox<SupermarketsDbContext>();
builder.Services.AddScoped<ISupermarketService, SupermarketService>();

var app = builder.Build();
app.UseServiceDefaults();
await app.MigrateAndSeedAsync<SupermarketsDbContext>(DemoSeeder.SeedAsync);
app.Run();

namespace PertoPreco.Supermarkets.Api
{
    /// <summary>Marker used by WebApplicationFactory in integration tests.</summary>
    public sealed class SupermarketsApiMarker;
}
