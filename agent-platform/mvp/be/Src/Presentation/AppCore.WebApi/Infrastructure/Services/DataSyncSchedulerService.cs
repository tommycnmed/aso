using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Services;

public sealed class DataSyncSchedulerService : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(60);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DataSyncSchedulerService> _logger;

    public DataSyncSchedulerService(IServiceScopeFactory scopeFactory, ILogger<DataSyncSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TickInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Data sync scheduler tick thất bại.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
                break;
        }
    }

    private async Task RunTickAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var now = DateTimeOffset.UtcNow;
        var candidates = await db.Connections.AsNoTracking()
            .Where(c => !c.IsDeleted && c.SyncEnabled && c.SyncFrequencyMinutes > 0 && c.AccessTokenEncrypted != null)
            .ToListAsync(ct);

        var due = candidates
            .Where(c => c.LastSyncAt is null || c.LastSyncAt <= now.AddMinutes(-c.SyncFrequencyMinutes))
            .ToList();
        if (due.Count == 0)
            return;

        var dueIds = due.Select(c => c.Id).ToList();
        var activeConnectionIds = await db.SyncJobs.AsNoTracking()
            .Where(j => dueIds.Contains(j.ConnectionId) && (j.Status == "pending" || j.Status == "running"))
            .Select(j => j.ConnectionId)
            .Distinct()
            .ToListAsync(ct);

        foreach (var connection in due.Where(c => !activeConnectionIds.Contains(c.Id)))
            await RunConnectionAsync(connection.Id, connection.TenantId, ct);
    }

    private async Task RunConnectionAsync(Guid connectionId, string tenantId, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.Clear();
            tenantContext.SetTenant(tenantId, null);

            var runner = scope.ServiceProvider.GetRequiredService<ISyncRunner>();
            var summary = await runner.RunAsync(new SyncRunRequest(connectionId, null, "schedule"), ct);

            _logger.LogInformation(
                "Đồng bộ tự động connection {ConnectionId}: {Records} bản ghi / {Datasets} dataset (thành công: {Success}).",
                connectionId, summary.RecordsProcessed, summary.DatasetsSynced, summary.Success);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Đồng bộ tự động connection {ConnectionId} thất bại.", connectionId);
        }
    }
}
