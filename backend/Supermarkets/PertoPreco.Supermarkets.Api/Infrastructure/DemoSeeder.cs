using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Supermarkets.Api.Application;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.Supermarkets.Api.Infrastructure;

/// <summary>
/// Fictitious demonstration data (pilot region: São Paulo, around Av. Paulista).
/// Runs once on an empty database and goes through the domain model, so events are emitted too.
/// Ids are fixed because the other services' demo data reference them.
/// </summary>
public static class DemoSeeder
{
    public static async Task SeedAsync(SupermarketsDbContext db, CancellationToken ct)
    {
        if (await db.Supermarkets.AnyAsync(ct)) return;

        var bomPreco = Supermarket.Create("Mercado Bom Preço", "11222333000181", "contato@bompreco.demo", "(11) 3000-1001", Id(1));
        bomPreco.AddUnit("Bom Preço Paulista", "Av. Paulista, 1500 - Bela Vista", "São Paulo", "SP", "01310200", -23.5629, -46.6544, "Seg-Dom 7h-23h", UnitId(1));
        bomPreco.AddUnit("Bom Preço Vila Mariana", "R. Domingos de Morais, 2200 - Vila Mariana", "São Paulo", "SP", "04036100", -23.5935, -46.6372, "Seg-Sáb 7h-22h", UnitId(2));

        var economia = Supermarket.Create("Supermercado Economia", "44555666000181", "parcerias@economia.demo", "(11) 3000-2002", Id(2));
        economia.AddUnit("Economia Consolação", "R. da Consolação, 2600 - Consolação", "São Paulo", "SP", "01416000", -23.5560, -46.6610, "24 horas", UnitId(3));
        economia.AddUnit("Economia Pinheiros", "R. dos Pinheiros, 900 - Pinheiros", "São Paulo", "SP", "05422001", -23.5660, -46.6870, "Seg-Dom 8h-22h", UnitId(4));

        var familia = Supermarket.Create("Rede Família", "77888999000181", "loja@redefamilia.demo", "(11) 3000-3003", Id(3));
        familia.AddUnit("Família Liberdade", "R. da Glória, 300 - Liberdade", "São Paulo", "SP", "01510000", -23.5590, -46.6360, "Seg-Sáb 7h-21h", UnitId(5));
        familia.AddUnit("Família Santana", "Av. Cruzeiro do Sul, 3000 - Santana", "São Paulo", "SP", "02031000", -23.5020, -46.6250, "Seg-Dom 7h-22h", UnitId(6));

        foreach (var s in new[] { bomPreco, economia, familia })
        {
            foreach (var u in s.Units) u.ChangeStatus(UnitStatus.Active, s);
            db.Supermarkets.Add(s);
            db.EnqueueEvent(SupermarketService.Source, BuildingBlocks.Messaging.EventTypes.SupermarketCreated, Mapping.ToEvent(s));
            foreach (var u in s.Units)
                db.EnqueueEvent(SupermarketService.Source, BuildingBlocks.Messaging.EventTypes.UnitCreated, Mapping.ToEvent(u, s));
        }
        await db.SaveChangesAsync(ct);
    }

    public static Guid Id(int n) => Guid.Parse($"10000000-0000-0000-0000-{n:D12}");
    public static Guid UnitId(int n) => Guid.Parse($"11000000-0000-0000-0000-{n:D12}");
}
