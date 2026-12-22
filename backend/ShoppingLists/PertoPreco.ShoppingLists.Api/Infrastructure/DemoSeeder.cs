using Microsoft.EntityFrameworkCore;
using PertoPreco.ShoppingLists.Api.Domain;

namespace PertoPreco.ShoppingLists.Api.Infrastructure;

/// <summary>Demo list located at MASP / Av. Paulista (São Paulo) with a 5 km radius.</summary>
public static class DemoSeeder
{
    public static readonly (double Lat, double Lng) DemoLocation = (-23.5614, -46.6559);

    public static async Task SeedAsync(ShoppingListsDbContext db, CancellationToken ct)
    {
        if (await db.ShoppingLists.AnyAsync(ct)) return;
        var list = ShoppingList.Create("Compra do mês", "Consumidor demo", DemoLocation.Lat, DemoLocation.Lng, 5,
            Guid.Parse("30000000-0000-0000-0000-000000000001"));
        list.AddItem(new ProductSnapshot(ProductId(1), "Arroz Branco Tipo 1", "Grão Nobre", "5 kg", true), 2);
        list.AddItem(new ProductSnapshot(ProductId(2), "Feijão Carioca Tipo 1", "Grão Nobre", "1 kg", true), 1);
        list.AddItem(new ProductSnapshot(ProductId(3), "Óleo de Soja", "Campo Dourado", "900 ml", true), 2);
        list.AddItem(new ProductSnapshot(ProductId(5), "Café Torrado e Moído", "Serra Alta", "500 g", true), 1);
        list.AddItem(new ProductSnapshot(ProductId(6), "Leite Integral UHT", "Leite Bom", "1 L", true), 6);
        db.ShoppingLists.Add(list);
        await db.SaveChangesAsync(ct);
    }

    private static Guid ProductId(int n) => Guid.Parse($"21000000-0000-0000-0000-{n:D12}");
}
