using Microsoft.AspNetCore.Mvc;
using PertoPreco.Supermarkets.Api.Application;

namespace PertoPreco.Supermarkets.Api.Controllers;

/// <summary>Store units and proximity search (F02, F03, F09).</summary>
[ApiController]
[Route("api/units")]
[Produces("application/json")]
public sealed class UnitsController(ISupermarketService service) : ControllerBase
{
    /// <summary>
    /// Lists units. With latitude/longitude, returns only units within the radius (1–20 km, default 5),
    /// ordered by straight-line distance. Example: <c>?latitude=-23.5614&amp;longitude=-46.6559&amp;radiusKm=5&amp;status=Active</c>
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UnitResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<UnitResponse>> List([FromQuery] UnitQuery query, CancellationToken ct) => service.ListUnitsAsync(query, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UnitResponse> Get(Guid id, CancellationToken ct) => service.GetUnitAsync(id, ct);

    /// <summary>Updates a unit. Publishes <c>UnitUpdated</c>.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UnitResponse> Update(Guid id, UnitRequest request, CancellationToken ct) => service.UpdateUnitAsync(id, request, ct);

    /// <summary>Approves (Active) or suspends (Inactive) a unit. Activation requires valid coordinates.</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UnitResponse> ChangeStatus(Guid id, UnitStatusRequest request, CancellationToken ct) =>
        service.ChangeUnitStatusAsync(id, request.Status, ct);

    /// <summary>Logical delete of a unit (status Inactive).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.ChangeUnitStatusAsync(id, Domain.UnitStatus.Inactive, ct);
        return NoContent();
    }
}
