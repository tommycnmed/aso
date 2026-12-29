using AppCore.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Middlewares;

public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;

    public TenantContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, ITenantResolver tenantResolver)
    {
        try
        {
            var tenantCode = context.Request.Headers["X-Tenant-ID"].ToString();
            if (!string.IsNullOrWhiteSpace(tenantCode))
            {
                var resolved = await tenantResolver.ResolveByCodeAsync(tenantCode, context.RequestAborted);
                if (resolved is not null)
                {
                    tenantContext.SetTenant(resolved.Value.TenantId, resolved.Value.TenantCode);
                }
            }
        }
        finally
        {
            try
            {
                await _next(context);
            }
            finally
            {
                tenantContext.Clear();
            }
        }
    }
}
