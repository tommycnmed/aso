using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class TenantResolver : ITenantResolver
{
    private readonly MasterDbContext _dbContext;

    public TenantResolver(MasterDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(string? TenantId, string? TenantCode)?> ResolveByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var tenant = await _dbContext.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Code == code && !t.IsDeleted, cancellationToken);
        if (tenant is null)
            return null;

        return (tenant.Id.ToString(), tenant.Code);
    }
}
