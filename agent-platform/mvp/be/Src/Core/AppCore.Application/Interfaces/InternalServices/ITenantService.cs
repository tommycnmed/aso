using AppCore.Domain.Entities.Masters;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces
{
    public interface ITenantService
    {
        Task UpgradeAllTenantsAsync();

        Task UpgradeTenantAsync(Tenant tenant);

        Task SeedAllTenantMenusAsync();
        
        Task MigrateAllTenantsDataAsync();
        
        Task SyncDynamicReportTemplatesToAllTenantsAsync();

        Task<List<Tenant>> GetAllTenantsAsync();
    }
}
