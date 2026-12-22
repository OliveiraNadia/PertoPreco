using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Products.Api.Domain;
using PertoPreco.Products.Api.Infrastructure;

namespace PertoPreco.Products.Api.Application;

public interface IProductService
{
    Task<PagedResult<ProductResponse>> ListAsync(ProductQuery query, CancellationToken ct);
    Task<ProductResponse> GetAsync(Guid id, CancellationToken ct);
    Task<ProductResponse> GetByEanAsync(string ean, CancellationToken ct);
    Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken ct);
    Task<ProductResponse> UpdateAsync(Guid id, ProductRequest request, CancellationToken ct);
    Task DeactivateAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(CancellationToken ct);
    Task<CategoryResponse> CreateCategoryAsync(CategoryRequest request, CancellationToken ct);
    Task<CategoryResponse> UpdateCategoryAsync(Guid id, CategoryRequest request, CancellationToken ct);
    Task DeleteCategoryAsync(Guid id, CancellationToken ct);
}

public sealed class ProductService(ProductsDbContext db, ILogger<ProductService> logger) : IProductService
{
    public const string Source = EventSources.Products;

    public async Task<PagedResult<ProductResponse>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var q = db.Products.Include(p => p.Category).AsNoTracking();
        if (query.Status is not null) q = q.Where(p => p.Status == query.Status);
        if (query.CategoryId is not null) q = q.Where(p => p.CategoryId == query.CategoryId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var like = $"%{term}%";
            q = q.Where(p => EF.Functions.ILike(p.Name, like) || EF.Functions.ILike(p.Brand, like) || p.Ean == term);
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(p => p.Name).ThenBy(p => p.Brand)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new PagedResult<ProductResponse>(items.Select(p => p.ToResponse()).ToList(), query.Page, query.PageSize, total);
    }

    public async Task<ProductResponse> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct)).ToResponse();

    public async Task<ProductResponse> GetByEanAsync(string ean, CancellationToken ct)
    {
        var normalized = Gtin.Normalize(ean);
        var p = await db.Products.Include(x => x.Category).AsNoTracking().FirstOrDefaultAsync(x => x.Ean == normalized, ct)
                ?? throw new NotFoundException("Produto com EAN", ean);
        return p.ToResponse();
    }

    public async Task<ProductResponse> CreateAsync(ProductRequest r, CancellationToken ct)
    {
        var category = await FindCategoryAsync(r.CategoryId, ct);
        var product = Product.Create(r.Name, r.Brand, r.Ean, category.Id, r.PackageSize, r.PackageUnit, r.Description);
        await EnsureUniqueEanAsync(product.Ean, null, ct);
        db.Products.Add(product);
        db.EnqueueEvent(Source, EventTypes.ProductCreated, Mapping.ToEvent(product, category.Name));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Product {ProductId} '{Name}' (EAN {Ean}) created", product.Id, product.Name, product.Ean);
        return (await LoadAsync(product.Id, ct)).ToResponse();
    }

    public async Task<ProductResponse> UpdateAsync(Guid id, ProductRequest r, CancellationToken ct)
    {
        var product = await LoadAsync(id, ct, track: true);
        var category = await FindCategoryAsync(r.CategoryId, ct);
        var wasActive = product.Status == ProductStatus.Active;
        product.Update(r.Name, r.Brand, r.Ean, category.Id, r.PackageSize, r.PackageUnit, r.Description, r.Status);
        await EnsureUniqueEanAsync(product.Ean, id, ct);
        var eventType = wasActive && product.Status == ProductStatus.Inactive ? EventTypes.ProductDeactivated : EventTypes.ProductUpdated;
        db.EnqueueEvent(Source, eventType, Mapping.ToEvent(product, category.Name));
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(id, ct)).ToResponse();
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct)
    {
        var product = await LoadAsync(id, ct, track: true);
        if (product.Status == ProductStatus.Inactive) return;
        product.Deactivate();
        db.EnqueueEvent(Source, EventTypes.ProductDeactivated, Mapping.ToEvent(product, product.Category!.Name));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Product {ProductId} deactivated (logical delete)", id);
    }

    public async Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(CancellationToken ct) =>
        await db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new CategoryResponse(c.Id, c.Name, db.Products.Count(p => p.CategoryId == c.Id)))
            .ToListAsync(ct);

    public async Task<CategoryResponse> CreateCategoryAsync(CategoryRequest r, CancellationToken ct)
    {
        var category = Category.Create(r.Name);
        if (await db.Categories.AnyAsync(c => c.Name.ToLower() == category.Name.ToLower(), ct))
            throw new ConflictException("Já existe uma categoria com este nome.");
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return new CategoryResponse(category.Id, category.Name, 0);
    }

    public async Task<CategoryResponse> UpdateCategoryAsync(Guid id, CategoryRequest r, CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct);
        category.Rename(r.Name);
        await db.SaveChangesAsync(ct);
        return new CategoryResponse(category.Id, category.Name, await db.Products.CountAsync(p => p.CategoryId == id, ct));
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct);
        if (await db.Products.AnyAsync(p => p.CategoryId == id, ct))
            throw new ConflictException("A categoria possui produtos e não pode ser excluída.");
        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Category> FindCategoryAsync(Guid id, CancellationToken ct) =>
        await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
        ?? throw new DomainValidationException("CategoryId", "Categoria inexistente.");

    private async Task<Product> LoadAsync(Guid id, CancellationToken ct, bool track = false)
    {
        var q = db.Products.Include(p => p.Category).AsQueryable();
        if (!track) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Produto", id);
    }

    private async Task EnsureUniqueEanAsync(string ean, Guid? ignoreId, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Ean == ean && p.Id != ignoreId, ct))
            throw new ConflictException($"Já existe um produto com o EAN {ean}.");
    }
}
