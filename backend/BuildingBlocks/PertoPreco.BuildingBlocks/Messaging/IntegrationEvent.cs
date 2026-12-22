using System.Text.Json;
using System.Text.Json.Serialization;

namespace PertoPreco.BuildingBlocks.Messaging;

/// <summary>Envelope for every event exchanged through the broker.</summary>
public sealed record IntegrationEvent(
    Guid EventId,
    string EventType,
    string Source,
    DateTimeOffset OccurredAt,
    string CorrelationId,
    JsonElement Payload)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public string RoutingKey => $"{Source}.{EventType}";

    public T PayloadAs<T>() => Payload.Deserialize<T>(JsonOptions)
        ?? throw new InvalidOperationException($"Payload of {EventType} could not be read as {typeof(T).Name}.");

    public static IntegrationEvent Create(string source, string eventType, object payload, string correlationId) =>
        new(Guid.NewGuid(), eventType, source, DateTimeOffset.UtcNow, correlationId,
            JsonSerializer.SerializeToElement(payload, JsonOptions));
}

/// <summary>Event names shared by producers and consumers (the published language between contexts).</summary>
public static class EventTypes
{
    public const string SupermarketCreated = nameof(SupermarketCreated);
    public const string SupermarketUpdated = nameof(SupermarketUpdated);
    public const string SupermarketDeactivated = nameof(SupermarketDeactivated);
    public const string UnitCreated = nameof(UnitCreated);
    public const string UnitUpdated = nameof(UnitUpdated);
    public const string UnitStatusChanged = nameof(UnitStatusChanged);
    public const string ProductCreated = nameof(ProductCreated);
    public const string ProductUpdated = nameof(ProductUpdated);
    public const string ProductDeactivated = nameof(ProductDeactivated);
    public const string PricePublished = nameof(PricePublished);
    public const string PriceUpdated = nameof(PriceUpdated);
    public const string PriceDeactivated = nameof(PriceDeactivated);
    public const string OfferPublished = nameof(OfferPublished);
    public const string PriceFlaggedForReview = nameof(PriceFlaggedForReview);
    public const string EventProcessingFailed = nameof(EventProcessingFailed);
}

public static class EventSources
{
    public const string Supermarkets = "supermarkets";
    public const string Products = "products";
    public const string Prices = "prices";
    public const string Platform = "platform";
}
