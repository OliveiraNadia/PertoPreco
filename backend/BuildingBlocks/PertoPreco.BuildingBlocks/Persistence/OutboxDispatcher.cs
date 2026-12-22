using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PertoPreco.BuildingBlocks.Messaging;

namespace PertoPreco.BuildingBlocks.Persistence;

/// <summary>Polls the outbox and publishes pending events in order (at-least-once delivery).</summary>
public sealed class OutboxDispatcher<TContext>(IServiceScopeFactory scopeFactory, ILogger<OutboxDispatcher<TContext>> logger)
    : BackgroundService where TContext : DbContext, IMessagingDbContext
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Outbox dispatch cycle failed: {Error}", ex.Message);
            }
            await Task.Delay(Interval, stoppingToken).ContinueWith(_ => { });
        }
    }

    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var pending = await db.OutboxMessages
            .Where(m => m.PublishedAt == null)
            .OrderBy(m => m.OccurredAt)
            .Take(50)
            .ToListAsync(ct);
        var published = 0;
        foreach (var message in pending)
        {
            try
            {
                await publisher.PublishAsync(message.ToEvent(), ct);
                message.PublishedAt = DateTimeOffset.UtcNow;
                published++;
            }
            catch (Exception ex)
            {
                message.Attempts++;
                message.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                logger.LogWarning("Outbox publish failed for {EventType} {EventId}: {Error}", message.EventType, message.Id, ex.Message);
                break;
            }
            finally
            {
                await db.SaveChangesAsync(ct);
            }
        }
        return published;
    }
}
