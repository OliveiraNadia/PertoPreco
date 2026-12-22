using Microsoft.AspNetCore.Mvc;
using PertoPreco.PricesOffers.Api.Application;

namespace PertoPreco.PricesOffers.Api.Controllers;

/// <summary>Prices per product and store unit, with validity, history and review (F05, F10, F11).</summary>
[ApiController]
[Route("api/prices")]
[Produces("application/json")]
public sealed class PricesController(IPriceService service) : ControllerBase
{
    /// <summary>Lists prices (inactive ones only when status=Inactive is requested).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PriceResponse>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PriceResponse>> List([FromQuery] PriceQuery query, CancellationToken ct) => service.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PriceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PriceResponse> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    /// <summary>
    /// Publishes a price. Without ValidUntil it is valid for 7 days. A price deviating more than 50% from the
    /// average goes to review. Publishes <c>PricePublished</c> / <c>OfferPublished</c> or <c>PriceFlaggedForReview</c>.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<PriceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PriceResponse>> Create(PriceRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Updates amount, offer data or validity (history is kept). Publishes <c>PriceUpdated</c>.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<PriceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PriceResponse> Update(Guid id, PriceRequest request, CancellationToken ct) => service.UpdateAsync(id, request, ct);

    /// <summary>Logical delete (status Inactive, kept in history). Publishes <c>PriceDeactivated</c>.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeactivateAsync(id, ct);
        return NoContent();
    }

    /// <summary>Change history of a price.</summary>
    [HttpGet("{id:guid}/history")]
    public Task<IReadOnlyList<PriceHistoryResponse>> History(Guid id, CancellationToken ct) => service.HistoryAsync(id, ct);

    /// <summary>Administrator decision on a price under review (US11).</summary>
    [HttpPatch("{id:guid}/review")]
    [ProducesResponseType<PriceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PriceResponse> Review(Guid id, ReviewRequest request, CancellationToken ct) => service.ReviewAsync(id, request.Approve, ct);

    /// <summary>
    /// Batch lookup consumed synchronously by the Shopping Lists service:
    /// <c>?productIds=a&amp;productIds=b&amp;unitIds=x</c>. Returns each price with its validity state.
    /// </summary>
    [HttpGet("lookup")]
    [ProducesResponseType<IReadOnlyList<PriceLookupItem>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PriceLookupItem>> Lookup([FromQuery] Guid[] productIds, [FromQuery] Guid[] unitIds, CancellationToken ct) =>
        service.LookupAsync(productIds, unitIds, ct);
}

/// <summary>Current offers (F08).</summary>
[ApiController]
[Route("api/offers")]
[Produces("application/json")]
public sealed class OffersController(IPriceService service) : ControllerBase
{
    /// <summary>Offers within validity; with a location, only those within the radius. Sponsored ones first.</summary>
    [HttpGet]
    public Task<IReadOnlyList<PriceResponse>> List([FromQuery] double? latitude, [FromQuery] double? longitude, [FromQuery] double? radiusKm, CancellationToken ct) =>
        service.CurrentOffersAsync(latitude, longitude, radiusKm, ct);
}

/// <summary>Local copies of products and store units, built from events (shows the asynchronous integration).</summary>
[ApiController]
[Route("api/references")]
[Produces("application/json")]
public sealed class ReferencesController(ReferenceDataService service) : ControllerBase
{
    [HttpGet("products")]
    public Task<IReadOnlyList<ProductReferenceResponse>> Products([FromQuery] bool? active, CancellationToken ct) => service.ProductsAsync(active, ct);

    [HttpGet("units")]
    public Task<IReadOnlyList<UnitReferenceResponse>> Units([FromQuery] bool? active, CancellationToken ct) => service.UnitsAsync(active, ct);
}
