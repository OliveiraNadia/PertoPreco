using Microsoft.EntityFrameworkCore;
using PertoPreco.PricesOffers.Api.Domain;

namespace PertoPreco.PricesOffers.Api.Infrastructure;

/// <summary>
/// Fictitious prices for the demo. The reference copies are pre-seeded with the same fixed ids used by the
/// Supermarkets and Products seeders (LastEventAt = MinValue, so their events overwrite them as normal).
/// Includes an expired price (US05), offers (one sponsored, US08) and a discrepant price under review (US11).
/// </summary>
public static class DemoSeeder
{
    public static async Task SeedAsync(PricesDbContext db, CancellationToken ct)
    {
        if (await db.Prices.AnyAsync(ct)) return;
        var now = DateTimeOffset.UtcNow;

        (int n, string name, string brand, string ean, string pack)[] products =
        [
            (1, "Arroz Branco Tipo 1", "Grão Nobre", "7899100000019", "5 kg"), (2, "Feijão Carioca Tipo 1", "Grão Nobre", "7899100000026", "1 kg"),
            (3, "Óleo de Soja", "Campo Dourado", "7899100000033", "900 ml"), (4, "Açúcar Refinado", "Doce Vale", "7899100000040", "1 kg"),
            (5, "Café Torrado e Moído", "Serra Alta", "7899100000057", "500 g"), (6, "Leite Integral UHT", "Leite Bom", "7899100000064", "1 L"),
            (7, "Macarrão Espaguete", "Massa Nonna", "7899100000071", "500 g"), (8, "Sabão em Pó", "Brilho Max", "7899100000088", "1.6 kg"),
            (9, "Papel Higiênico Folha Dupla", "Suave", "7899100000095", "12 un"), (10, "Detergente Líquido Neutro", "Brilho Max", "7899100000101", "500 ml"),
            (11, "Farinha de Trigo", "Moinho Sul", "7899100000118", "1 kg"), (12, "Manteiga com Sal", "Leite Bom", "7899100000125", "200 g"),
        ];
        foreach (var p in products.Where(p => db.ProductReferences.Find(ProductId(p.n)) is null))
            db.ProductReferences.Add(new ProductReference { ProductId = ProductId(p.n), Name = p.name, Brand = p.brand, Ean = p.ean, Packaging = p.pack, Active = true, LastEventAt = DateTimeOffset.MinValue });

        (int n, int s, string sName, string name, double lat, double lng)[] units =
        [
            (1, 1, "Mercado Bom Preço", "Bom Preço Paulista", -23.5629, -46.6544), (2, 1, "Mercado Bom Preço", "Bom Preço Vila Mariana", -23.5935, -46.6372),
            (3, 2, "Supermercado Economia", "Economia Consolação", -23.5560, -46.6610), (4, 2, "Supermercado Economia", "Economia Pinheiros", -23.5660, -46.6870),
            (5, 3, "Rede Família", "Família Liberdade", -23.5590, -46.6360), (6, 3, "Rede Família", "Família Santana", -23.5020, -46.6250),
        ];
        foreach (var u in units.Where(u => db.UnitReferences.Find(UnitId(u.n)) is null))
            db.UnitReferences.Add(new UnitReference { UnitId = UnitId(u.n), SupermarketId = SupermarketId(u.s), SupermarketName = u.sName, Name = u.name, City = "São Paulo", Latitude = u.lat, Longitude = u.lng, UnitActive = true, SupermarketActive = true, LastEventAt = DateTimeOffset.MinValue });

        // product -> (unit -> amount)
        var matrix = new Dictionary<int, (int unit, decimal amount)[]>
        {
            [1] = [(1, 24.90m), (2, 25.50m), (3, 23.45m), (4, 26.90m), (6, 21.90m)],
            [2] = [(1, 8.90m), (2, 9.20m), (3, 8.49m), (4, 9.99m), (5, 9.49m), (6, 7.99m)],
            [3] = [(1, 6.99m), (2, 7.29m), (3, 7.49m), (4, 6.79m), (5, 7.19m), (6, 6.49m)],
            [4] = [(1, 4.49m), (2, 4.69m), (5, 4.39m), (6, 4.19m)],
            [5] = [(1, 18.90m), (2, 19.50m), (5, 19.90m), (6, 16.90m)],
            [6] = [(1, 4.99m), (3, 5.19m), (4, 4.89m), (5, 5.09m), (6, 4.59m)],
            [7] = [(1, 4.29m), (3, 3.99m), (4, 4.49m), (5, 4.19m)],
            [8] = [(1, 19.90m), (3, 18.49m), (5, 21.90m)],
            [9] = [(1, 21.90m), (2, 22.50m), (3, 20.99m)],
            [10] = [(1, 2.49m), (3, 2.29m), (4, 2.59m), (6, 2.19m)],
            [11] = [(1, 5.49m), (5, 5.19m)],
            [12] = [(1, 11.90m), (3, 12.49m)],
        };
        var validity = (From: now.AddDays(-1), Until: now.AddDays(90));
        foreach (var (product, entries) in matrix)
            foreach (var (unit, amount) in entries)
                db.Prices.Add(Price.Create(ProductId(product), UnitId(unit),
                    new PriceTerms(amount, null, false, null, false, validity.From, validity.Until), null, now));

        // Offers (US08): one sponsored.
        db.Prices.Add(Price.Create(ProductId(1), UnitId(5), new PriceTerms(22.99m, 27.90m, true, "Oferta da semana", false, validity.From, now.AddDays(30)), null, now));
        db.Prices.Add(Price.Create(ProductId(5), UnitId(3), new PriceTerms(17.99m, 21.90m, true, "Café em promoção", true, validity.From, now.AddDays(30)), null, now));
        db.Prices.Add(Price.Create(ProductId(9), UnitId(5), new PriceTerms(19.99m, 24.90m, true, "Leve 12 pague menos", false, validity.From, now.AddDays(30)), null, now));
        db.Prices.Add(Price.Create(ProductId(12), UnitId(4), new PriceTerms(10.99m, 13.90m, true, "Oferta relâmpago", false, validity.From, now.AddDays(30)), null, now));
        // Expired price (shown as "desatualizado", left out of the comparison — CT10).
        db.Prices.Add(Price.Create(ProductId(6), UnitId(2), new PriceTerms(5.29m, null, false, null, false, now.AddDays(-20), now.AddDays(-2)), null, now));
        // Discrepant price: average ≈ R$ 4,44 vs R$ 0,99 → under review (CT15).
        db.Prices.Add(Price.Create(ProductId(4), UnitId(3), new PriceTerms(0.99m, null, false, null, false, validity.From, validity.Until), 4.44m, now));

        await db.SaveChangesAsync(ct);
    }

    public static Guid SupermarketId(int n) => Guid.Parse($"10000000-0000-0000-0000-{n:D12}");
    public static Guid UnitId(int n) => Guid.Parse($"11000000-0000-0000-0000-{n:D12}");
    public static Guid ProductId(int n) => Guid.Parse($"21000000-0000-0000-0000-{n:D12}");
}
