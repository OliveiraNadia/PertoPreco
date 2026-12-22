using Microsoft.AspNetCore.Mvc;
using PertoPreco.ShoppingLists.Api.Application;

namespace PertoPreco.ShoppingLists.Api.Controllers;

/// <summary>Shopping lists, items and the price comparison between stores (F04, F06, F07).</summary>
[ApiController]
[Route("api/shopping-lists")]
[Produces("application/json")]
public sealed class ShoppingListsController(IShoppingListService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ShoppingListResponse>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ShoppingListResponse>> List(CancellationToken ct) => service.ListAsync(ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ShoppingListResponse> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    /// <summary>Creates a list with location and search radius (1–20 km, default 5).</summary>
    [HttpPost]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ShoppingListResponse>> Create(ShoppingListRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Updates name, owner, location and radius of a list.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ShoppingListResponse> Update(Guid id, ShoppingListRequest request, CancellationToken ct) => service.UpdateAsync(id, request, ct);

    /// <summary>Deletes a list and its items.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Adds a product (validated synchronously in the Catalogue). Repeated products add up the quantity.</summary>
    [HttpPost("{id:guid}/items")]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<ShoppingListResponse> AddItem(Guid id, AddItemRequest request, CancellationToken ct) => service.AddItemAsync(id, request, ct);

    /// <summary>Changes the quantity of an item.</summary>
    [HttpPut("{id:guid}/items/{itemId:guid}")]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status200OK)]
    public Task<ShoppingListResponse> UpdateItem(Guid id, Guid itemId, UpdateItemRequest request, CancellationToken ct) =>
        service.UpdateItemAsync(id, itemId, request.Quantity, ct);

    /// <summary>Removes an item from the list.</summary>
    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [ProducesResponseType<ShoppingListResponse>(StatusCodes.Status200OK)]
    public Task<ShoppingListResponse> RemoveItem(Guid id, Guid itemId, CancellationToken ct) => service.RemoveItemAsync(id, itemId, ct);

    /// <summary>
    /// Compares the list across active stores in the radius: price per item, total per store, distance,
    /// "x de y itens", ranking (Total | Distance | CostBenefit) and savings. Calls Supermarkets and Prices synchronously.
    /// </summary>
    [HttpGet("{id:guid}/comparison")]
    [ProducesResponseType<ComparisonResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<ComparisonResponse> Compare(Guid id, [FromQuery] ComparisonQuery query, CancellationToken ct) => service.CompareAsync(id, query, ct);
}
