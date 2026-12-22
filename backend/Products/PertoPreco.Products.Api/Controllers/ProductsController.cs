using Microsoft.AspNetCore.Mvc;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.Products.Api.Application;

namespace PertoPreco.Products.Api.Controllers;

/// <summary>Product catalogue identified by EAN/GTIN (F04, F10).</summary>
[ApiController]
[Route("api/products")]
[Produces("application/json")]
public sealed class ProductsController(IProductService service) : ControllerBase
{
    /// <summary>Searches products by name, brand or EAN, with pagination.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProductResponse>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ProductResponse>> List([FromQuery] ProductQuery query, CancellationToken ct) => service.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductResponse> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    /// <summary>Finds the exact product for a barcode (CT05).</summary>
    [HttpGet("ean/{ean}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductResponse> GetByEan(string ean, CancellationToken ct) => service.GetByEanAsync(ean, ct);

    /// <summary>Registers a product. Publishes <c>ProductCreated</c>.</summary>
    [HttpPost]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductResponse>> Create(ProductRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Updates a product. Publishes <c>ProductUpdated</c> (or <c>ProductDeactivated</c>).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ProductResponse> Update(Guid id, ProductRequest request, CancellationToken ct) => service.UpdateAsync(id, request, ct);

    /// <summary>Logical delete (status Inactive). Publishes <c>ProductDeactivated</c>.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeactivateAsync(id, ct);
        return NoContent();
    }
}

/// <summary>Product categories.</summary>
[ApiController]
[Route("api/categories")]
[Produces("application/json")]
public sealed class CategoriesController(IProductService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CategoryResponse>> List(CancellationToken ct) => service.ListCategoriesAsync(ct);

    [HttpPost]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryResponse>> Create(CategoryRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateCategoryAsync(request, ct));

    [HttpPut("{id:guid}")]
    public Task<CategoryResponse> Update(Guid id, CategoryRequest request, CancellationToken ct) => service.UpdateCategoryAsync(id, request, ct);

    /// <summary>Physical delete, only when no product references the category (referential integrity).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteCategoryAsync(id, ct);
        return NoContent();
    }
}
