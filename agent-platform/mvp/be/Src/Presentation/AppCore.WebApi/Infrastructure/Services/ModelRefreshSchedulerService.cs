using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Interfaces;
using AppCore.Domain.Constants;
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

public sealed class ModelRefreshSchedulerService : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ModelRefreshSchedulerService> _logger;

    public ModelRefreshSchedulerService(IServiceScopeFactory scopeFactory, ILogger<ModelRefreshSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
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
                _logger.LogError(ex, "Model refresh scheduler tick thất bại.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
                break;
        }
    }

    private async Task RunTickAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var candidates = await db.DataModels.AsNoTracking()
            .Where(m => !m.IsDeleted
                && m.StorageMode == StorageModes.Materialized
                && m.Status == ModelStatuses.Published
                && m.PublishedVersion != null
                && m.RefreshPolicyJson != null)
            .Select(m => new { m.Id, m.TenantId, m.RefreshPolicyJson, m.LastRefreshedAt })
            .ToListAsync(ct);

        if (candidates.Count == 0)
            return;

        var now = DateTimeOffset.UtcNow;
        foreach (var model in candidates)
        {
            var policy = ModelRefreshSchedule.Parse(model.RefreshPolicyJson);
            if (!ModelRefreshSchedule.HasSchedule(policy) || !ModelRefreshSchedule.IsDue(policy, model.LastRefreshedAt, now))
                continue;

            await RefreshAsync(model.Id, model.TenantId, ct);
        }
    }

    private async Task RefreshAsync(Guid modelId, string tenantId, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.Clear();
            tenantContext.SetTenant(tenantId, null);

            var materializer = scope.ServiceProvider.GetRequiredService<IModelMaterializer>();
            var result = await materializer.RefreshAsync(modelId, "cron", ct);
            if (!result.Success)
            {
                _logger.LogWarning("Làm mới model {ModelId} theo lịch thất bại: {Errors}",
                    modelId, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Làm mới model {ModelId} theo lịch thất bại.", modelId);
        }
    }
}
