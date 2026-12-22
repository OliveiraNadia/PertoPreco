using System.Globalization;
using System.Text.Json;
using PertoPreco.BuildingBlocks.Messaging;

namespace PertoPreco.Notifications.Worker.Application;

public sealed record TeamsMessage(string Title, string Description, string Subject, DateTimeOffset OccurredAtBrasilia, string EventType, string CorrelationId);

/// <summary>Turns a domain event into a human-readable Teams notification (Adaptive Card).</summary>
public static class TeamsMessageBuilder
{
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3); // America/Sao_Paulo has no DST since 2019
    private static readonly CultureInfo PtBr = CultureInfo.InvariantCulture;

    public static TeamsMessage Build(IntegrationEvent e)
    {
        var p = e.Payload;
        string S(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        string M(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? "R$ " + v.GetDecimal().ToString("0.00", PtBr).Replace('.', ',') : "";

        var (title, description, subject) = e.EventType switch
        {
            "SupermarketCreated" => ("🏪 Novo supermercado cadastrado", $"O parceiro {S("name")} (CNPJ {S("cnpj")}) foi cadastrado na plataforma.", $"Supermercado: {S("name")}"),
            "ProductCreated" => ("🛒 Novo produto publicado no catálogo", $"{S("name")} — {S("brand")} ({S("packaging")}), EAN {S("ean")}.", $"Produto: {S("name")}"),
            "PricePublished" => ("💲 Novo preço recebido", $"{S("productName")} por {M("amount")} em {S("supermarketName")} – {S("unitName")}.", $"Produto: {S("productName")} · Unidade: {S("unitName")}"),
            "OfferPublished" => ("🔥 Oferta publicada", $"{S("offerTitle")}: {S("productName")} de {M("regularAmount")} por {M("amount")} em {S("supermarketName")} – {S("unitName")}.", $"Produto: {S("productName")} · Unidade: {S("unitName")}"),
            "PriceFlaggedForReview" => ("⚠️ Preço enviado para revisão", $"{S("productName")} por {M("amount")} em {S("unitName")}. {S("reviewReason")}", $"Produto: {S("productName")} · Unidade: {S("unitName")}"),
            "EventProcessingFailed" => ("🚨 Erro crítico no processamento de evento", $"O evento {S("failedEventType")} ({S("failedEventId")}) falhou na fila {S("queue")} após as retentativas e foi para a DLQ. Erro: {S("error")}", $"Fila: {S("queue")}"),
            "SupermarketUpdated" => ("🏪 Supermercado atualizado", $"Dados do parceiro {S("name")} foram atualizados.", $"Supermercado: {S("name")}"),
            "SupermarketDeactivated" => ("⛔ Supermercado inativado", $"{S("name")} e suas unidades saíram das buscas.", $"Supermercado: {S("name")}"),
            "UnitCreated" => ("📍 Nova unidade cadastrada", $"{S("supermarketName")} – {S("name")} ({S("city")}) aguarda aprovação.", $"Unidade: {S("name")}"),
            "UnitUpdated" => ("📍 Unidade atualizada", $"{S("supermarketName")} – {S("name")} foi atualizada.", $"Unidade: {S("name")}"),
            "UnitStatusChanged" => ("📍 Status de unidade alterado", $"{S("supermarketName")} – {S("name")}: {S("status")}.", $"Unidade: {S("name")}"),
            "ProductUpdated" => ("🛒 Produto atualizado", $"{S("name")} — {S("brand")} ({S("packaging")}).", $"Produto: {S("name")}"),
            "ProductDeactivated" => ("🛒 Produto inativado", $"{S("name")} saiu do catálogo ativo.", $"Produto: {S("name")}"),
            "PriceUpdated" => ("💲 Preço atualizado", $"{S("productName")} agora por {M("amount")} em {S("supermarketName")} – {S("unitName")}.", $"Produto: {S("productName")} · Unidade: {S("unitName")}"),
            "PriceDeactivated" => ("💲 Preço removido", $"Preço de {S("productName")} em {S("unitName")} saiu das comparações.", $"Produto: {S("productName")} · Unidade: {S("unitName")}"),
            _ => ($"Evento {e.EventType}", $"Evento {e.EventType} publicado por {e.Source}.", e.Source)
        };
        return new TeamsMessage(title, description, subject, e.OccurredAt.ToOffset(Brasilia), e.EventType, e.CorrelationId);
    }

    /// <summary>Payload accepted by Teams incoming webhooks and by Teams Workflows ("Post to a channel when a webhook request is received").</summary>
    public static object ToAdaptiveCard(TeamsMessage m) => new
    {
        type = "message",
        attachments = new[]
        {
            new
            {
                contentType = "application/vnd.microsoft.card.adaptive",
                contentUrl = (string?)null,
                content = new Dictionary<string, object>
                {
                    ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
                    ["type"] = "AdaptiveCard",
                    ["version"] = "1.4",
                    ["msteams"] = new { width = "Full" },
                    ["body"] = new object[]
                    {
                        new { type = "TextBlock", text = "PertoPreço", weight = "Bolder", color = "Good", size = "Small" },
                        new { type = "TextBlock", text = m.Title, weight = "Bolder", size = "Medium", wrap = true },
                        new { type = "TextBlock", text = m.Description, wrap = true },
                        new
                        {
                            type = "FactSet",
                            facts = new[]
                            {
                                new { title = "Evento", value = m.EventType },
                                new { title = "Data/hora", value = m.OccurredAtBrasilia.ToString("dd/MM/yyyy HH:mm:ss", PtBr) + " (Brasília)" },
                                new { title = "Referência", value = m.Subject },
                                new { title = "Correlation ID", value = m.CorrelationId }
                            }
                        }
                    }
                }
            }
        }
    };
}
