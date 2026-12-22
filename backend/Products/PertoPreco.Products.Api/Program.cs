using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.Products.Api.Application;
using PertoPreco.Products.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("Catálogo de Produtos", "Produtos padronizados por EAN/GTIN: marca, categoria e embalagem (F04, F10).")
       .AddServiceDatabase<ProductsDbContext>()
       .AddMessaging()
       .AddOutbox<ProductsDbContext>();
builder.Services.AddScoped<IProductService, ProductService>();

var app = builder.Build();
app.UseServiceDefaults();
await app.MigrateAndSeedAsync<ProductsDbContext>(DemoSeeder.SeedAsync);
app.Run();

namespace PertoPreco.Products.Api
{
    /// <summary>Marker used by WebApplicationFactory in integration tests.</summary>
    public sealed class ProductsApiMarker;
}
