using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.Forms;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client.Exceptions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public abstract class QueueConsumerService<T>(IQueueConsumer consumer, ILogger logger) : BackgroundService
    where T : class
{
    protected abstract string Destination { get; }

    protected abstract string ConsumerGroup { get; }

    protected ILogger Logger { get; } = logger;

    protected abstract Task HandleAsync(T payload, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retryDelay = TimeSpan.FromSeconds(2);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await consumer.ConsumeAsync(
                    new QueueConsumerOptions<T>(Destination, ConsumerGroup,
                        (message, ct) => HandleAsync(message.Payload, ct)),
                    stoppingToken);

                retryDelay = TimeSpan.FromSeconds(2);
            }
            catch (BrokerUnreachableException ex) when (!stoppingToken.IsCancellationRequested)
            {
                Logger.LogWarning(ex, "Broker không sẵn sàng cho {Queue} — thử lại sau {Delay} giây.",
                    Destination, retryDelay.TotalSeconds);
                try
                {
                    await Task.Delay(retryDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                retryDelay = TimeSpan.FromSeconds(Math.Min(retryDelay.TotalSeconds * 2, 30));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Consumer {Queue} lỗi — thử lại sau 5 giây.", Destination);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}

public sealed class DatasetSyncedRefreshConsumer(
    IQueueConsumer consumer,
    IServiceScopeFactory scopeFactory,
    ILogger<DatasetSyncedRefreshConsumer> logger)
    : QueueConsumerService<DatasetsSyncedMessage>(consumer, logger)
{
    protected override string Destination => ModelRefreshQueueNames.DatasetsSynced;

    protected override string ConsumerGroup => ModelRefreshQueueNames.DatasetsSyncedConsumerGroup;

    protected override async Task HandleAsync(DatasetsSyncedMessage payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(payload.TenantId) || payload.DatasetIds.Count == 0)
            return;

        using var scope = scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Clear();
        tenantContext.SetTenant(payload.TenantId, null);

        var materializer = scope.ServiceProvider.GetRequiredService<IModelMaterializer>();
        var refreshed = await materializer.RefreshDependentsAsync(payload.DatasetIds, "sync", ct);
        if (refreshed > 0)
            Logger.LogInformation("Đã làm mới {Count} model materialized sau khi đồng bộ connection {ConnectionId}.",
                refreshed, payload.ConnectionId);
    }
}

public sealed class FormSubmittedRefreshConsumer(
    IQueueConsumer consumer,
    IServiceScopeFactory scopeFactory,
    ILogger<FormSubmittedRefreshConsumer> logger)
    : QueueConsumerService<FormSubmittedMessage>(consumer, logger)
{
    protected override string Destination => FormQueueNames.Submitted;

    protected override string ConsumerGroup => "appcore-form-submitted-refresh";

    protected override async Task HandleAsync(FormSubmittedMessage payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(payload.TenantCode))
            return;

        using var scope = scopeFactory.CreateScope();
        var tenantResolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();
        var resolved = await tenantResolver.ResolveByCodeAsync(payload.TenantCode, ct);
        if (resolved is null)
        {
            Logger.LogWarning("Không tìm thấy tenant {TenantCode} để làm mới model sau khi gửi form {FormCode}.",
                payload.TenantCode, payload.FormCode);
            return;
        }

        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Clear();
        tenantContext.SetTenant(resolved.Value.TenantId, resolved.Value.TenantCode);

        var materializer = scope.ServiceProvider.GetRequiredService<IModelMaterializer>();
        var refreshed = await materializer.RefreshDependentsAsync([payload.DatasetId], "form", ct);
        if (refreshed > 0)
            Logger.LogInformation("Đã làm mới {Count} model materialized sau khi gửi form {FormCode}.",
                refreshed, payload.FormCode);
    }
}
