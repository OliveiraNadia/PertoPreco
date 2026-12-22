using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Hosting;

namespace PertoPreco.Supermarkets.Api.Domain;

public enum SupermarketStatus { Active, Inactive }

public enum UnitStatus { PendingApproval, Active, Inactive }

/// <summary>Partner supermarket chain (aggregate root). Owns its store units.</summary>
public sealed class Supermarket
{
    private Supermarket() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Cnpj { get; private set; } = "";
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public SupermarketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<StoreUnit> Units { get; private set; } = [];

    public static Supermarket Create(string name, string cnpj, string? email, string? phone, Guid? id = null)
    {
        var s = new Supermarket { Id = id ?? Guid.NewGuid(), Status = SupermarketStatus.Active, CreatedAt = DateTimeOffset.UtcNow };
        s.Apply(name, cnpj, email, phone);
        return s;
    }

    public void Update(string name, string cnpj, string? email, string? phone, SupermarketStatus status)
    {
        Apply(name, cnpj, email, phone);
        if (status == SupermarketStatus.Inactive) Deactivate();
        else Status = SupermarketStatus.Active;
    }

    /// <summary>Logical delete: the chain and all its units leave the searches, history is preserved.</summary>
    public void Deactivate()
    {
        Status = SupermarketStatus.Inactive;
        foreach (var unit in Units.Where(u => u.Status != UnitStatus.Inactive))
            unit.ChangeStatus(UnitStatus.Inactive, this);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public StoreUnit AddUnit(string name, string address, string city, string state, string zipCode,
        double? latitude, double? longitude, string? openingHours, Guid? id = null)
    {
        if (Status == SupermarketStatus.Inactive)
            throw new DomainValidationException("Não é possível cadastrar unidades em um supermercado inativo.");
        var unit = StoreUnit.Create(Id, name, address, city, state, zipCode, latitude, longitude, openingHours, id);
        Units.Add(unit);
        UpdatedAt = DateTimeOffset.UtcNow;
        return unit;
    }

    private void Apply(string name, string cnpj, string? email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2)
            throw new DomainValidationException(nameof(Name), "Nome deve ter ao menos 2 caracteres.");
        if (!Domain.Cnpj.IsValid(cnpj))
            throw new DomainValidationException(nameof(Cnpj), "CNPJ inválido.");
        Name = name.Trim();
        Cnpj = Domain.Cnpj.Normalize(cnpj);
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>A physical store of a chain. Only active units with valid coordinates appear in searches (US09).</summary>
public sealed class StoreUnit
{
    private StoreUnit() { }

    public Guid Id { get; private set; }
    public Guid SupermarketId { get; private set; }
    public Supermarket? Supermarket { get; private set; }
    public string Name { get; private set; } = "";
    public string Address { get; private set; } = "";
    public string City { get; private set; } = "";
    public string State { get; private set; } = "";
    public string ZipCode { get; private set; } = "";
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public string? OpeningHours { get; private set; }
    public UnitStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public bool HasValidCoordinates => GeoMath.IsValidCoordinate(Latitude, Longitude);

    internal static StoreUnit Create(Guid supermarketId, string name, string address, string city, string state,
        string zipCode, double? latitude, double? longitude, string? openingHours, Guid? id)
    {
        var u = new StoreUnit
        {
            Id = id ?? Guid.NewGuid(),
            SupermarketId = supermarketId,
            Status = UnitStatus.PendingApproval,
            CreatedAt = DateTimeOffset.UtcNow
        };
        u.Update(name, address, city, state, zipCode, latitude, longitude, openingHours);
        return u;
    }

    public void Update(string name, string address, string city, string state, string zipCode,
        double? latitude, double? longitude, string? openingHours)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException(nameof(Name), "Nome da unidade é obrigatório.");
        if (string.IsNullOrWhiteSpace(address)) throw new DomainValidationException(nameof(Address), "Endereço é obrigatório.");
        if (string.IsNullOrWhiteSpace(state) || state.Trim().Length != 2)
            throw new DomainValidationException(nameof(State), "UF deve ter 2 letras.");
        var zip = new string((zipCode ?? "").Where(char.IsDigit).ToArray());
        if (zip.Length != 8) throw new DomainValidationException(nameof(ZipCode), "CEP deve ter 8 dígitos.");
        if ((latitude is null) != (longitude is null) || (latitude is not null && !GeoMath.IsValidCoordinate(latitude, longitude)))
            throw new DomainValidationException(nameof(Latitude), "Coordenadas inválidas.");

        Name = name.Trim();
        Address = address.Trim();
        City = (city ?? "").Trim();
        State = state.Trim().ToUpperInvariant();
        ZipCode = zip;
        Latitude = latitude;
        Longitude = longitude;
        OpeningHours = string.IsNullOrWhiteSpace(openingHours) ? null : openingHours.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
        if (Status == UnitStatus.Active && !HasValidCoordinates) Status = UnitStatus.PendingApproval;
    }

    /// <summary>Approval / inactivation rules of US09.</summary>
    public void ChangeStatus(UnitStatus status, Supermarket owner)
    {
        if (status == UnitStatus.Active)
        {
            if (owner.Status == SupermarketStatus.Inactive)
                throw new DomainValidationException(nameof(Status), "Supermercado inativo: a unidade não pode ser ativada.");
            if (!HasValidCoordinates)
                throw new DomainValidationException(nameof(Status), "Unidade sem coordenadas válidas não pode ser ativada.");
        }
        Status = status;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public double? DistanceFrom(double latitude, double longitude) =>
        HasValidCoordinates ? GeoMath.HaversineKm(latitude, longitude, Latitude!.Value, Longitude!.Value) : null;
}
