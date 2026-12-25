using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface ITenantResolver
{
    Task<(string? TenantId, string? TenantCode)?> ResolveByCodeAsync(string code, CancellationToken cancellationToken = default);
}
