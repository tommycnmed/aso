using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Ai;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Services;

public sealed class WidgetCommentarySchedulerService : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WidgetCommentarySchedulerService> _logger;
    private readonly bool _enabled;
    private readonly TimeOnly _runAt;
    private readonly int _maxTasksPerTenant;
    private readonly int _batchSize;
    private readonly int _parallelism;

    public WidgetCommentarySchedulerService(IServiceScopeFactory scopeFactory, IConfiguration configuration,
        ILogger<WidgetCommentarySchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        var section = configuration.GetSection("AiCommentary");
        _enabled = section.GetValue("Enabled", true);
        _runAt = TimeOnly.TryParse(section.GetValue("RunAt", "06:00"), CultureInfo.InvariantCulture, out var runAt) ? runAt : new TimeOnly(6, 0);
        _maxTasksPerTenant = Math.Max(1, section.GetValue("MaxTasksPerTenantPerDay", 200));
        _batchSize = Math.Clamp(section.GetValue("BatchSize", 20), 1, 200);
        _parallelism = Math.Clamp(section.GetValue("Parallelism", 4), 1, 16);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            _logger.LogInformation("Job AI nhận xét widget đang tắt (AiCommentary:Enabled = false).");
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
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
                var nowVn = DateTimeOffset.UtcNow.ToOffset(VietnamOffset);
                if (TimeOnly.FromDateTime(nowVn.DateTime) >= _runAt)
                    await PlanAsync(DateOnly.FromDateTime(nowVn.DateTime), stoppingToken);
                await ExecuteDueTasksAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Job AI nhận xét widget: tick thất bại.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
                break;
        }
    }

    private async Task PlanAsync(DateOnly today, CancellationToken ct)
    {
        List<string> tenants;
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var withAi = await db.Widgets.AsNoTracking()
                .Where(w => !w.IsDeleted && w.Status == StudioStatuses.Published && w.InteractionsJson != null
                    && EF.Functions.JsonContains(w.InteractionsJson, """{"aiCommentary":{"enabled":true}}"""))
                .Select(w => w.TenantId).Distinct().ToListAsync(ct);
            if (withAi.Count == 0)
                return;
            var planned = await db.AiCommentaryPlans.AsNoTracking()
                .Where(p => p.PlanDate == today && !p.IsDeleted)
                .Select(p => p.TenantId).ToListAsync(ct);
            tenants = withAi.Except(planned).ToList();
        }

        foreach (var tenantId in tenants)
            await PlanTenantAsync(tenantId, today, ct);
    }

    private async Task PlanTenantAsync(string tenantId, DateOnly today, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Clear();
        tenantContext.SetTenant(tenantId, null);
        var uow = scope.ServiceProvider.GetRequiredService<IApplicationUnitOfWork>();

        var plan = new AiCommentaryPlan { Id = Guid.NewGuid(), PlanDate = today, StartedAt = DateTimeOffset.UtcNow };
        try
        {
            await uow.Repository<AiCommentaryPlan>().AddAsync(plan, ct);
            await uow.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return;
        }

        try
        {
            var worker = scope.ServiceProvider.GetRequiredService<IAiCommentaryWorker>();
            var result = await worker.PlanAsync(today, _maxTasksPerTenant, ct);
            plan.WidgetsScanned = result.WidgetsScanned;
            plan.TasksCreated = result.TasksCreated;
            plan.Message = result.Message;
            _logger.LogInformation("AI nhận xét: tenant {TenantId} ngày {Date} — {Widgets} widget, {Tasks} task mới.",
                tenantId, today, result.WidgetsScanned, result.TasksCreated);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "AI nhận xét: lập kế hoạch tenant {TenantId} thất bại.", tenantId);
            plan.Message = $"Lập kế hoạch lỗi: {ex.Message}";
        }

        plan.FinishedAt = DateTimeOffset.UtcNow;
        await uow.Repository<AiCommentaryPlan>().UpdateAsync(plan, CancellationToken.None);
        await uow.SaveChangesAsync();
    }

    private async Task ExecuteDueTasksAsync(CancellationToken ct)
    {
        List<(Guid Id, string TenantId)> claimed;
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ids = await db.Database.SqlQuery<Guid>($"""
                UPDATE ai_commentary_tasks
                SET status = {AiCommentaryConstants.TaskStatuses.Running}, attempts = attempts + 1,
                    locked_until = now() + interval '10 minutes'
                WHERE id IN (
                    SELECT id FROM ai_commentary_tasks
                    WHERE is_deleted = false
                      AND ((status IN ({AiCommentaryConstants.TaskStatuses.Pending}, {AiCommentaryConstants.TaskStatuses.Failed})
                            AND next_attempt_at <= now() AND attempts < {AiCommentaryWorker.MaxAttempts})
                           OR (status = {AiCommentaryConstants.TaskStatuses.Running} AND locked_until < now()))
                    ORDER BY next_attempt_at
                    LIMIT {_batchSize}
                    FOR UPDATE SKIP LOCKED)
                RETURNING id AS "Value"
                """).ToListAsync(ct);
            if (ids.Count == 0)
                return;
            claimed = (await db.AiCommentaryTasks.AsNoTracking().Where(t => ids.Contains(t.Id))
                    .Select(t => new { t.Id, t.TenantId }).ToListAsync(ct))
                .Select(t => (t.Id, t.TenantId)).ToList();
        }

        await Parallel.ForEachAsync(claimed, new ParallelOptions { MaxDegreeOfParallelism = _parallelism, CancellationToken = ct },
            async (task, token) =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
                    tenantContext.Clear();
                    tenantContext.SetTenant(task.TenantId, null);
                    await scope.ServiceProvider.GetRequiredService<IAiCommentaryWorker>().ExecuteAsync(task.Id, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
                {
                    _logger.LogError(ex, "AI nhận xét: task {TaskId} lỗi.", task.Id);
                }
            });
    }
}
