using RabbitMQ.Client;

namespace PertoPreco.BuildingBlocks.Messaging;

/// <summary>
/// Broker topology (equivalent to the SNS topic → SQS queues + DLQ of the AWS design).
/// One topic exchange; each consumer owns a queue, a delayed retry queue and a dead-letter queue.
/// Every service declares the full topology at start-up so no event is dropped because a
/// consumer has not started yet. Declarations are idempotent.
/// </summary>
public static class MessagingTopology
{
    public const string Exchange = "pertopreco.events";

    public sealed record ConsumerQueue(string Name, string[] Bindings)
    {
        public string RetryQueue => $"{Name}.retry";
        public string DeadLetterQueue => $"{Name}.dlq";
    }

    /// <summary>Prices keeps a local copy of products and store units to validate references.</summary>
    public static readonly ConsumerQueue PricesReferences = new("prices.references",
        ["products.*", "supermarkets.UnitCreated", "supermarkets.UnitUpdated", "supermarkets.UnitStatusChanged",
         "supermarkets.SupermarketDeactivated", "supermarkets.SupermarketUpdated"]);

    /// <summary>Shopping lists refresh product snapshots of the items.</summary>
    public static readonly ConsumerQueue ShoppingListsProducts = new("shoppinglists.products",
        ["products.ProductUpdated", "products.ProductDeactivated"]);

    /// <summary>The notifier receives everything and decides what goes to Microsoft Teams.</summary>
    public static readonly ConsumerQueue NotificationsTeams = new("notifications.teams", ["#"]);

    // Note: in topic bindings '*' and '#' are only wildcards as whole words ("products.*"), never inside a word.
    public static readonly IReadOnlyList<ConsumerQueue> All = [PricesReferences, ShoppingListsProducts, NotificationsTeams];

    public static void Declare(IModel channel, int retryDelayMs)
    {
        channel.ExchangeDeclare(Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
        foreach (var q in All)
        {
            channel.QueueDeclare(q.Name, durable: true, exclusive: false, autoDelete: false);
            channel.QueueDeclare(q.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
            channel.QueueDeclare(q.RetryQueue, durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object>
                {
                    ["x-message-ttl"] = retryDelayMs,
                    ["x-dead-letter-exchange"] = "",
                    ["x-dead-letter-routing-key"] = q.Name
                });
            foreach (var binding in q.Bindings)
                channel.QueueBind(q.Name, Exchange, binding);
        }
    }
}
