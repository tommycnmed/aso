namespace AppCore.Application.Interfaces;

public interface ITenantContext
{
    string? TenantId { get; }

    string? TenantCode { get; }

    void SetTenant(string? tenantId, string? tenantCode);

    void Clear();
}
