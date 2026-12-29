using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client.Exceptions;

namespace AppCore.Infrastructure.Resources.Services;

public sealed class EntitySyncConsumerService : BackgroundService
{
    private const int MaxRetryLimit = 3;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IQueueConsumer _consumer;
    private readonly IQueuePublisher _publisher;
    private readonly ILogger<EntitySyncConsumerService> _logger;

    public EntitySyncConsumerService(
        IServiceScopeFactory scopeFactory,
        IQueueConsumer consumer,
        IQueuePublisher publisher,
        ILogger<EntitySyncConsumerService> logger)
    {
        _scopeFactory = scopeFactory;
        _consumer = consumer;
        _publisher = publisher;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retryDelay = TimeSpan.FromSeconds(2);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _consumer.ConsumeAsync(
                    new QueueConsumerOptions<EntityChangedMessage>(
                        EntitySyncQueueNames.Queue,
                        EntitySyncQueueNames.ConsumerGroup,
                        HandleMessageAsync),
                    stoppingToken);

                retryDelay = TimeSpan.FromSeconds(2);
            }
            catch (BrokerUnreachableException ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Message broker is unavailable. Retrying in {RetryDelaySeconds} seconds.", retryDelay.TotalSeconds);
                await Task.Delay(retryDelay, stoppingToken);
                retryDelay = TimeSpan.FromSeconds(Math.Min(retryDelay.TotalSeconds * 2, 30));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task HandleMessageAsync(QueueMessage<EntityChangedMessage> envelope, CancellationToken cancellationToken)
    {
        var message = envelope.Payload;
        if (string.IsNullOrWhiteSpace(message.EntityName))
            return;

        using var scope = _scopeFactory.CreateScope();
        try
        {
            await SetTenantAsync(scope.ServiceProvider, message.TenantIdentifier, cancellationToken);

            var handlers = scope.ServiceProvider
                .GetServices<IEntitySyncHandler>()
                .Where(handler => string.Equals(handler.EntityName, message.EntityName, StringComparison.OrdinalIgnoreCase));

            foreach (var handler in handlers)
                await handler.SyncAsync(message, scope.ServiceProvider, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Entity sync failed for {EntityName}", message.EntityName);
            await HandleFailureAsync(message, ex.Message, cancellationToken);
        }
    }

    private static async Task SetTenantAsync(IServiceProvider services, string? identifier, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return;

        var tenantContext = services.GetRequiredService<ITenantContext>();
        var resolver = services.GetRequiredService<ITenantResolver>();
        var resolved = await resolver.ResolveByCodeAsync(identifier, cancellationToken);
        if (resolved is null)
            throw new InvalidOperationException($"Tenant '{identifier}' was not found.");

        tenantContext.SetTenant(resolved.Value.TenantId, resolved.Value.TenantCode);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task HandleFailureAsync(EntityChangedMessage message, string error, CancellationToken cancellationToken)
    {
        if (message.RetryCount < MaxRetryLimit)
        {
            message.RetryCount++;
            await _publisher.PublishAsync(EntitySyncQueueNames.Queue, message, cancellationToken: cancellationToken);
            return;
        }

        await _publisher.PublishAsync(EntitySyncQueueNames.DeadLetterQueue, new EntitySyncFailure(message, error, DateTimeOffset.UtcNow), cancellationToken: cancellationToken);
    }

    private sealed record EntitySyncFailure(EntityChangedMessage Message, string Error, DateTimeOffset FailedAt);
}
