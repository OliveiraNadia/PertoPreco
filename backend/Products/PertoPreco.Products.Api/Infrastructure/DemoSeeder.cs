using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Products.Api.Application;
using PertoPreco.Products.Api.Domain;

namespace PertoPreco.Products.Api.Infrastructure;

/// <summary>Fictitious catalogue (brands and EANs are made up, with valid check digits).</summary>
public static class DemoSeeder
{
    public static async Task SeedAsync(ProductsDbContext db, CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(ct)) return;

        var categories = new[] { "Mercearia", "Laticínios", "Bebidas", "Limpeza", "Higiene", "Hortifruti" }
            .Select((name, i) => Category.Create(name, CategoryId(i + 1))).ToArray();
        db.Categories.AddRange(categories);
        var (mercearia, laticinios, limpeza, higiene) = (categories[0].Id, categories[1].Id, categories[3].Id, categories[4].Id);

        var products = new[]
        {
            Product.Create("Arroz Branco Tipo 1", "Grão Nobre", "7899100000019", mercearia, 5, PackageUnit.kg, "Arroz agulhinha tipo 1", ProductId(1)),
            Product.Create("Feijão Carioca Tipo 1", "Grão Nobre", "7899100000026", mercearia, 1, PackageUnit.kg, null, ProductId(2)),
            Product.Create("Óleo de Soja", "Campo Dourado", "7899100000033", mercearia, 900, PackageUnit.ml, null, ProductId(3)),
            Product.Create("Açúcar Refinado", "Doce Vale", "7899100000040", mercearia, 1, PackageUnit.kg, null, ProductId(4)),
            Product.Create("Café Torrado e Moído", "Serra Alta", "7899100000057", mercearia, 500, PackageUnit.g, "Café tradicional", ProductId(5)),
            Product.Create("Leite Integral UHT", "Leite Bom", "7899100000064", laticinios, 1, PackageUnit.L, null, ProductId(6)),
            Product.Create("Macarrão Espaguete", "Massa Nonna", "7899100000071", mercearia, 500, PackageUnit.g, null, ProductId(7)),
            Product.Create("Sabão em Pó", "Brilho Max", "7899100000088", limpeza, 1.6m, PackageUnit.kg, null, ProductId(8)),
            Product.Create("Papel Higiênico Folha Dupla", "Suave", "7899100000095", higiene, 12, PackageUnit.un, "12 rolos de 30 m", ProductId(9)),
            Product.Create("Detergente Líquido Neutro", "Brilho Max", "7899100000101", limpeza, 500, PackageUnit.ml, null, ProductId(10)),
            Product.Create("Farinha de Trigo", "Moinho Sul", "7899100000118", mercearia, 1, PackageUnit.kg, null, ProductId(11)),
            Product.Create("Manteiga com Sal", "Leite Bom", "7899100000125", laticinios, 200, PackageUnit.g, null, ProductId(12)),
        };
        db.Products.AddRange(products);
        var byId = categories.ToDictionary(c => c.Id, c => c.Name);
        foreach (var p in products)
            db.EnqueueEvent(ProductService.Source, EventTypes.ProductCreated, Mapping.ToEvent(p, byId[p.CategoryId]));
        await db.SaveChangesAsync(ct);
    }

    public static Guid CategoryId(int n) => Guid.Parse($"20000000-0000-0000-0000-{n:D12}");
    public static Guid ProductId(int n) => Guid.Parse($"21000000-0000-0000-0000-{n:D12}");
}
