namespace PertoPreco.PricesOffers.Api.Domain;

/// <summary>
/// Local, event-fed copy of a catalogue product (Database per Service: Prices never reads the Products database).
/// </summary>
public sealed class ProductReference
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Ean { get; set; } = "";
    public string Packaging { get; set; } = "";
    public bool Active { get; set; }
    public DateTimeOffset LastEventAt { get; set; }
}

/// <summary>Local, event-fed copy of a store unit from the Supermarkets service.</summary>
public sealed class UnitReference
{
    public Guid UnitId { get; set; }
    public Guid SupermarketId { get; set; }
    public string SupermarketName { get; set; } = "";
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool UnitActive { get; set; }
    public bool SupermarketActive { get; set; }
    public bool Active => UnitActive && SupermarketActive;
    public DateTimeOffset LastEventAt { get; set; }
}
