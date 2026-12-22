using Microsoft.AspNetCore.Mvc;
using PertoPreco.Supermarkets.Api.Application;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.Supermarkets.Api.Controllers;

/// <summary>Partner supermarket chains (F09).</summary>
[ApiController]
[Route("api/supermarkets")]
[Produces("application/json")]
public sealed class SupermarketsController(ISupermarketService service) : ControllerBase
{
    /// <summary>Lists supermarkets, optionally filtered by name/CNPJ and status.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SupermarketResponse>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<SupermarketResponse>> List([FromQuery] string? search, [FromQuery] SupermarketStatus? status, CancellationToken ct) =>
        service.ListAsync(search, status, ct);

    /// <summary>Gets one supermarket with its units.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<SupermarketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SupermarketResponse> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    /// <summary>Registers a supermarket. Publishes <c>SupermarketCreated</c>.</summary>
    [HttpPost]
    [ProducesResponseType<SupermarketResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupermarketResponse>> Create(SupermarketRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Updates a supermarket (status Inactive deactivates it). Publishes <c>SupermarketUpdated</c>.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<SupermarketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<SupermarketResponse> Update(Guid id, SupermarketRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    /// <summary>Logical delete: inactivates the supermarket and all its units (history is preserved).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeactivateAsync(id, ct);
        return NoContent();
    }

    /// <summary>Lists the units of a supermarket.</summary>
    [HttpGet("{id:guid}/units")]
    public Task<IReadOnlyList<UnitResponse>> ListUnits(Guid id, CancellationToken ct) =>
        service.ListUnitsAsync(new UnitQuery { SupermarketId = id }, ct);

    /// <summary>Registers a store unit (starts as PendingApproval). Publishes <c>UnitCreated</c>.</summary>
    [HttpPost("{id:guid}/units")]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UnitResponse>> AddUnit(Guid id, UnitRequest request, CancellationToken ct)
    {
        var unit = await service.AddUnitAsync(id, request, ct);
        return CreatedAtAction(nameof(UnitsController.Get), "Units", new { id = unit.Id }, unit);
    }
}
