using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Hosting;

namespace PertoPreco.ShoppingLists.Api.Domain;

/// <summary>Consumer's shopping list (aggregate root) with search location and radius (F02, F03, F04).</summary>
public sealed class ShoppingList
{
    public const int MaxItems = 50;
    public const int MaxQuantity = 99;
    public const double MinRadiusKm = 1, MaxRadiusKm = 20, DefaultRadiusKm = 5;

    private ShoppingList() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string? OwnerName { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public double RadiusKm { get; private set; } = DefaultRadiusKm;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<ShoppingListItem> Items { get; private set; } = [];

    public static ShoppingList Create(string name, string? ownerName, double? latitude, double? longitude, double? radiusKm, Guid? id = null)
    {
        var list = new ShoppingList { Id = id ?? Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        list.Update(name, ownerName, latitude, longitude, radiusKm);
        return list;
    }

    public void Update(string name, string? ownerName, double? latitude, double? longitude, double? radiusKm)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2)
            throw new DomainValidationException(nameof(Name), "Nome da lista deve ter ao menos 2 caracteres.");
        if ((latitude is null) != (longitude is null) || (latitude is not null && !GeoMath.IsValidCoordinate(latitude, longitude)))
            throw new DomainValidationException(nameof(Latitude), "Localização inválida.");
        Name = name.Trim();
        OwnerName = string.IsNullOrWhiteSpace(ownerName) ? null : ownerName.Trim();
        Latitude = latitude;
        Longitude = longitude;
        RadiusKm = ValidateRadius(radiusKm ?? DefaultRadiusKm);
        Touch();
    }

    /// <summary>Adds a product, or increases its quantity when it is already in the list.</summary>
    public ShoppingListItem AddItem(ProductSnapshot product, int quantity)
    {
        ValidateQuantity(quantity);
        var existing = Items.FirstOrDefault(i => i.ProductId == product.ProductId);
        if (existing is not null)
        {
            existing.ChangeQuantity(Math.Min(MaxQuantity, existing.Quantity + quantity));
            existing.Refresh(product);
            Touch();
            return existing;
        }
        if (Items.Count >= MaxItems)
            throw new DomainValidationException("Items", $"A lista aceita no máximo {MaxItems} itens.");
        var item = new ShoppingListItem(Guid.NewGuid(), Id, product, quantity);
        Items.Add(item);
        Touch();
        return item;
    }

    public ShoppingListItem ChangeQuantity(Guid itemId, int quantity)
    {
        ValidateQuantity(quantity);
        var item = FindItem(itemId);
        item.ChangeQuantity(quantity);
        Touch();
        return item;
    }

    public void RemoveItem(Guid itemId)
    {
        Items.Remove(FindItem(itemId));
        Touch();
    }

    public static double ValidateRadius(double radiusKm) =>
        radiusKm is < MinRadiusKm or > MaxRadiusKm
            ? throw new DomainValidationException("RadiusKm", "O raio deve estar entre 1 e 20 km.")
            : radiusKm;

    private static void ValidateQuantity(int quantity)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw new DomainValidationException("Quantity", $"A quantidade deve estar entre 1 e {MaxQuantity}.");
    }

    private ShoppingListItem FindItem(Guid itemId) =>
        Items.FirstOrDefault(i => i.Id == itemId) ?? throw new NotFoundException("Item da lista", itemId);

    private void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}

public sealed record ProductSnapshot(Guid ProductId, string Name, string Brand, string Packaging, bool Active);

public sealed class ShoppingListItem
{
    private ShoppingListItem() { }

    internal ShoppingListItem(Guid id, Guid listId, ProductSnapshot product, int quantity)
    {
        Id = id;
        ShoppingListId = listId;
        ProductId = product.ProductId;
        Quantity = quantity;
        AddedAt = DateTimeOffset.UtcNow;
        Refresh(product);
    }

    public Guid Id { get; private set; }
    public Guid ShoppingListId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = "";
    public string Brand { get; private set; } = "";
    public string Packaging { get; private set; } = "";
    public bool ProductActive { get; private set; } = true;
    public int Quantity { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    internal void ChangeQuantity(int quantity) => Quantity = quantity;

    /// <summary>Updates the local product snapshot (from a sync call or a ProductUpdated event).</summary>
    public void Refresh(ProductSnapshot product)
    {
        ProductName = product.Name;
        Brand = product.Brand;
        Packaging = product.Packaging;
        ProductActive = product.Active;
    }
}
