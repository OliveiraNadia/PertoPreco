using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.Notifications.Worker.Application;

namespace PertoPreco.Notifications.Worker.Controllers;

/// <summary>Teams notification status and delivery log.</summary>
[ApiController]
[Route("api/notifications")]
[Produces("application/json")]
public sealed class NotificationsController(DeliveryLog log, ITeamsNotifier notifier, IOptions<TeamsOptions> options) : ControllerBase
{
    /// <summary>Latest processed events and the result of each Teams delivery.</summary>
    [HttpGet]
    public IReadOnlyList<DeliveryRecord> List([FromQuery] int take = 50) => log.Latest(Math.Clamp(take, 1, 200));

    /// <summary>Whether the webhook is configured (the URL itself is never returned).</summary>
    [HttpGet("status")]
    public object Status() => new { teamsConfigured = notifier.IsConfigured, notifiedEvents = options.Value.Events };

    /// <summary>Sends a test card to the configured Teams channel.</summary>
    [HttpPost("test")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Test(CancellationToken ct)
    {
        var message = new TeamsMessage("✅ Teste de integração PertoPreço", "Mensagem de teste enviada pelo serviço de notificações.",
            "Configuração do webhook", DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)), "TeamsWebhookTest", CorrelationContext.Current);
        var (success, status, detail) = await notifier.SendAsync(message, ct);
        log.Add(new DeliveryRecord(Guid.NewGuid(), message.EventType, message.Title, message.Description,
            success ? DeliveryStatus.Sent : DeliveryStatus.Failed, detail, status, DateTimeOffset.UtcNow, message.CorrelationId));
        return success
            ? Ok(new { delivered = true, httpStatus = status, detail })
            : Problem(statusCode: 503, title: "Falha no envio ao Teams", detail: detail);
    }
}
