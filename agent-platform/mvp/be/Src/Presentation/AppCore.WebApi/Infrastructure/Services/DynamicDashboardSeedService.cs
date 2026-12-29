using AppCore.Application.Features.DashboardStudio.Sales;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Services;

public sealed class DynamicDashboardSeedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DynamicDashboardSeedService> _logger;

    public DynamicDashboardSeedService(IServiceScopeFactory scopeFactory, IConfiguration configuration,
        ILogger<DynamicDashboardSeedService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("SeedSettings:SystemModels", true)
            && !_configuration.GetValue("SeedSettings:SalesApp", false))
            return;

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        List<(Guid Id, string Code)> tenants;
        try
        {
            var master = scope.ServiceProvider.GetRequiredService<IMasterUnitOfWork>();
            tenants = await SystemModelSeeder.LoadTenantsAsync(master, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Bỏ qua seed model hệ thống: không đọc được danh sách tenant.");
            return;
        }

        var seedModels = _configuration.GetValue("SeedSettings:SystemModels", true);
        var seedSalesApp = _configuration.GetValue("SeedSettings:SalesApp", false);
        foreach (var tenant in tenants)
        {
            if (stoppingToken.IsCancellationRequested)
                break;
            try
            {
                using var tenantScope = _scopeFactory.CreateScope();
                var tenantContext = tenantScope.ServiceProvider.GetRequiredService<ITenantContext>();
                tenantContext.SetTenant(tenant.Id.ToString(), tenant.Code);
                try
                {
                    var uow = tenantScope.ServiceProvider.GetRequiredService<IApplicationUnitOfWork>();
                    if (seedModels)
                    {
                        var models = await SystemModelSeeder.EnsureAsync(uow, tenant.Id.ToString(), stoppingToken);
                        _logger.LogInformation("Seed model hệ thống tenant {Tenant}: tạo {Created}, bỏ qua {Skipped}, lỗi {Issues}.",
                            tenant.Code, models.Created, models.Skipped, models.Issues.Count);
                    }
                    if (seedSalesApp)
                    {
                        var user = tenantScope.ServiceProvider.GetRequiredService<IAuthenticatedUserService>();
                        var queryService = tenantScope.ServiceProvider.GetRequiredService<IModelQueryService>();
                        foreach (var catalog in new[] { SalesAppCatalog.Definition, WarehouseAppCatalog.Definition })
                        {
                            var seeded = await SalesAppSeeder.EnsureAsync(catalog, uow, user, queryService, tenantContext, stoppingToken);
                            _logger.LogInformation(
                                "Seed ứng dụng {App}: {Datasets} dataset, {Models} model, {Widgets} widget, {Dashboards} page, menu {Menu}, lỗi {Issues}.",
                                catalog.ShortName, seeded.DatasetsFound, seeded.ModelsCreated, seeded.WidgetsCreated, seeded.DashboardsCreated,
                                seeded.MenuCreated, seeded.Issues.Count);
                            foreach (var issue in seeded.Issues.Take(30))
                                _logger.LogWarning("Seed {App}: {Issue}", catalog.ShortName, issue);
                        }
                    }
                }
                finally
                {
                    tenantContext.Clear();
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Seed dữ liệu Dynamic Dashboard thất bại cho tenant {Tenant}.", tenant.Code);
            }
        }
    }
}
