using AppCore.Application.Interfaces;
using AppCore.Domain.Entities.Masters;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class TenantService : ITenantService
{
    private readonly IMasterUnitOfWork _uow;

    public TenantService(IMasterUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<List<Tenant>> GetAllTenantsAsync()
    {
        return (await _uow.Repository<Tenant>().GetAllAsync()).ToList();
    }

    public Task UpgradeAllTenantsAsync()
    {
        return Task.CompletedTask;
    }

    public Task UpgradeTenantAsync(Tenant tenant)
    {
        return Task.CompletedTask;
    }

    public Task SeedAllTenantMenusAsync()
    {
        return Task.CompletedTask;
    }

    public Task MigrateAllTenantsDataAsync()
    {
        return Task.CompletedTask;
    }

    public Task SyncDynamicReportTemplatesToAllTenantsAsync()
    {
        return Task.CompletedTask;
    }
}
