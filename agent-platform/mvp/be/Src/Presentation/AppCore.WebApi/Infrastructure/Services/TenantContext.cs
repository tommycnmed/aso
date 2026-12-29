using AppCore.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Threading;

namespace AppCore.WebApi.Infrastructure.Services;

public sealed class TenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private static readonly AsyncLocal<Holder> _holder = new();

    public TenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? TenantId => _holder.Value?.TenantId;

    public string? TenantCode => _holder.Value?.TenantCode;

    public void SetTenant(string? tenantId, string? tenantCode)
    {
        _holder.Value ??= new Holder();
        _holder.Value.TenantId = tenantId;
        _holder.Value.TenantCode = tenantCode;
    }

    public void Clear()
    {
        _holder.Value = null;
    }

    private sealed class Holder
    {
        public string? TenantId;
        public string? TenantCode;
    }
}
