using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Supermarkets.Api.Domain;
using PertoPreco.Supermarkets.Api.Infrastructure;

namespace PertoPreco.Supermarkets.Api.Application;

public interface ISupermarketService
{
    Task<IReadOnlyList<SupermarketResponse>> ListAsync(string? search, SupermarketStatus? status, CancellationToken ct);
    Task<SupermarketResponse> GetAsync(Guid id, CancellationToken ct);
    Task<SupermarketResponse> CreateAsync(SupermarketRequest request, CancellationToken ct);
    Task<SupermarketResponse> UpdateAsync(Guid id, SupermarketRequest request, CancellationToken ct);
    Task DeactivateAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<UnitResponse>> ListUnitsAsync(UnitQuery query, CancellationToken ct);
    Task<UnitResponse> GetUnitAsync(Guid id, CancellationToken ct);
    Task<UnitResponse> AddUnitAsync(Guid supermarketId, UnitRequest request, CancellationToken ct);
    Task<UnitResponse> UpdateUnitAsync(Guid id, UnitRequest request, CancellationToken ct);
    Task<UnitResponse> ChangeUnitStatusAsync(Guid id, UnitStatus status, CancellationToken ct);
}

public sealed class SupermarketService(SupermarketsDbContext db, ILogger<SupermarketService> logger) : ISupermarketService
{
    public const string Source = EventSources.Supermarkets;
    public const double MinRadiusKm = 1, MaxRadiusKm = 20, DefaultRadiusKm = 5;

    public async Task<IReadOnlyList<SupermarketResponse>> ListAsync(string? search, SupermarketStatus? status, CancellationToken ct)
    {
        var q = db.Supermarkets.Include(s => s.Units).AsNoTracking();
        if (status is not null) q = q.Where(s => s.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            var digits = Cnpj.Normalize(search);
            q = q.Where(s => EF.Functions.ILike(s.Name, term) || (digits.Length > 0 && s.Cnpj.Contains(digits)));
        }
        var list = await q.OrderBy(s => s.Name).ToListAsync(ct);
        return list.Select(s => s.ToResponse()).ToList();
    }

    public async Task<SupermarketResponse> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct)).ToResponse();

    public async Task<SupermarketResponse> CreateAsync(SupermarketRequest r, CancellationToken ct)
    {
        var supermarket = Supermarket.Create(r.Name, r.Cnpj, r.Email, r.Phone);
        await EnsureUniqueCnpjAsync(supermarket.Cnpj, null, ct);
        db.Supermarkets.Add(supermarket);
        db.EnqueueEvent(Source, EventTypes.SupermarketCreated, Mapping.ToEvent(supermarket));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Supermarket {SupermarketId} '{Name}' created", supermarket.Id, supermarket.Name);
        return supermarket.ToResponse();
    }

    public async Task<SupermarketResponse> UpdateAsync(Guid id, SupermarketRequest r, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct, track: true);
        var wasActive = s.Status == SupermarketStatus.Active;
        s.Update(r.Name, r.Cnpj, r.Email, r.Phone, r.Status);
        await EnsureUniqueCnpjAsync(s.Cnpj, id, ct);
        db.EnqueueEvent(Source, EventTypes.SupermarketUpdated, Mapping.ToEvent(s));
        if (wasActive && s.Status == SupermarketStatus.Inactive) EnqueueDeactivation(s);
        await db.SaveChangesAsync(ct);
        return s.ToResponse();
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct)
    {
        var s = await LoadAsync(id, ct, track: true);
        if (s.Status == SupermarketStatus.Inactive) return;
        s.Deactivate();
        EnqueueDeactivation(s);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Supermarket {SupermarketId} deactivated (logical delete)", id);
    }

    public async Task<IReadOnlyList<UnitResponse>> ListUnitsAsync(UnitQuery query, CancellationToken ct)
    {
        var q = db.Units.Include(u => u.Supermarket).AsNoTracking();
        if (query.Status is not null) q = q.Where(u => u.Status == query.Status);
        if (query.SupermarketId is not null) q = q.Where(u => u.SupermarketId == query.SupermarketId);
        var units = await q.OrderBy(u => u.Name).ToListAsync(ct);

        if (query.Latitude is null && query.Longitude is null)
            return units.Select(u => u.ToResponse(u.Supermarket!.Name)).ToList();

        if (!BuildingBlocks.Hosting.GeoMath.IsValidCoordinate(query.Latitude, query.Longitude))
            throw new DomainValidationException("Latitude", "Localização inválida: informe latitude e longitude válidas.");
        var radius = query.RadiusKm ?? DefaultRadiusKm;
        if (radius is < MinRadiusKm or > MaxRadiusKm)
            throw new DomainValidationException("RadiusKm", "O raio deve estar entre 1 e 20 km.");

        return units
            .Select(u => (Unit: u, Distance: u.DistanceFrom(query.Latitude!.Value, query.Longitude!.Value)))
            .Where(x => x.Distance is not null && x.Distance <= radius)
            .OrderBy(x => x.Distance)
            .Select(x => x.Unit.ToResponse(x.Unit.Supermarket!.Name, x.Distance))
            .ToList();
    }

    public async Task<UnitResponse> GetUnitAsync(Guid id, CancellationToken ct)
    {
        var u = await db.Units.Include(x => x.Supermarket).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Unidade", id);
        return u.ToResponse(u.Supermarket!.Name);
    }

    public async Task<UnitResponse> AddUnitAsync(Guid supermarketId, UnitRequest r, CancellationToken ct)
    {
        var s = await LoadAsync(supermarketId, ct, track: true);
        var unit = s.AddUnit(r.Name, r.Address, r.City, r.State, r.ZipCode, r.Latitude, r.Longitude, r.OpeningHours);
        db.Units.Add(unit);
        db.EnqueueEvent(Source, EventTypes.UnitCreated, Mapping.ToEvent(unit, s));
        await db.SaveChangesAsync(ct);
        return unit.ToResponse(s.Name);
    }

    public async Task<UnitResponse> UpdateUnitAsync(Guid id, UnitRequest r, CancellationToken ct)
    {
        var u = await LoadUnitAsync(id, ct);
        u.Update(r.Name, r.Address, r.City, r.State, r.ZipCode, r.Latitude, r.Longitude, r.OpeningHours);
        db.EnqueueEvent(Source, EventTypes.UnitUpdated, Mapping.ToEvent(u, u.Supermarket!));
        await db.SaveChangesAsync(ct);
        return u.ToResponse(u.Supermarket!.Name);
    }

    public async Task<UnitResponse> ChangeUnitStatusAsync(Guid id, UnitStatus status, CancellationToken ct)
    {
        var u = await LoadUnitAsync(id, ct);
        if (u.Status == status) return u.ToResponse(u.Supermarket!.Name);
        u.ChangeStatus(status, u.Supermarket!);
        db.EnqueueEvent(Source, EventTypes.UnitStatusChanged, Mapping.ToEvent(u, u.Supermarket!));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Unit {UnitId} status changed to {Status}", id, status);
        return u.ToResponse(u.Supermarket!.Name);
    }

    private void EnqueueDeactivation(Supermarket s)
    {
        db.EnqueueEvent(Source, EventTypes.SupermarketDeactivated, Mapping.ToEvent(s));
        foreach (var u in s.Units) db.EnqueueEvent(Source, EventTypes.UnitStatusChanged, Mapping.ToEvent(u, s));
    }

    private async Task<Supermarket> LoadAsync(Guid id, CancellationToken ct, bool track = false)
    {
        var q = db.Supermarkets.Include(s => s.Units).AsQueryable();
        if (!track) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Supermercado", id);
    }

    private async Task<StoreUnit> LoadUnitAsync(Guid id, CancellationToken ct) =>
        await db.Units.Include(u => u.Supermarket).FirstOrDefaultAsync(u => u.Id == id, ct)
        ?? throw new NotFoundException("Unidade", id);

    private async Task EnsureUniqueCnpjAsync(string cnpj, Guid? ignoreId, CancellationToken ct)
    {
        if (await db.Supermarkets.AnyAsync(s => s.Cnpj == cnpj && s.Id != ignoreId, ct))
            throw new ConflictException("Já existe um supermercado cadastrado com este CNPJ.");
    }
}
