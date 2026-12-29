using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Masters;
using Microsoft.AspNetCore.Http;
using System;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Middlewares;

public class TenantSubscriptionMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task InvokeAsync(
        HttpContext context,
        ITenantContext tenantContext,
        IMasterUnitOfWork masterUow)
    {
        if (!ShouldValidate(context, tenantContext)
            || !Guid.TryParse(tenantContext.TenantId, out var tenantId))
        {
            await next(context);
            return;
        }

        var tenant = await masterUow.Repository<Tenant>().GetByIdAsync(tenantId, context.RequestAborted);
        if (tenant is null || tenant.IsDeleted)
        {
            await next(context);
            return;
        }

        if (string.Equals(tenant.Status, "Locked", StringComparison.OrdinalIgnoreCase))
        {
            await WriteForbiddenAsync(
                context,
                "Tài khoản doanh nghiệp đã bị khoá. Vui lòng liên hệ nhà cung cấp hệ thống.");
            return;
        }

        if (string.Equals(tenant.Status, "Paused", StringComparison.OrdinalIgnoreCase))
        {
            await WriteForbiddenAsync(
                context,
                "Tài khoản doanh nghiệp đang tạm dừng. Vui lòng liên hệ nhà cung cấp hệ thống.");
            return;
        }

        if (tenant.PlanExpiresAt is { } expiresAt && expiresAt <= DateTimeOffset.UtcNow)
        {
            await WriteForbiddenAsync(
                context,
                $"Gói đăng ký \"{TenantPlanTypes.GetLabel(tenant.Plan)}\" của doanh nghiệp đã hết hạn " +
                $"ngày {FormatExpiry(tenant, expiresAt)}. Vui lòng liên hệ nhà cung cấp hệ thống để gia hạn.");
            return;
        }

        await next(context);
    }

    private static bool ShouldValidate(HttpContext context, ITenantContext tenantContext)
    {
        if (string.IsNullOrWhiteSpace(tenantContext.TenantId))
            return false;

        return context.User?.Identity?.IsAuthenticated == true;
    }

    private static string FormatExpiry(Tenant tenant, DateTimeOffset expiresAt)
    {
        try
        {
            var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.Timezone);
            return TimeZoneInfo.ConvertTime(expiresAt, timezone).ToString("dd/MM/yyyy");
        }
        catch (Exception)
        {
            return expiresAt.UtcDateTime.ToString("dd/MM/yyyy");
        }
    }

    private static async Task WriteForbiddenAsync(HttpContext context, string description)
    {
        context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";

        var result = BaseResult.Failure(new Error(ErrorCode.TenantInactive, description));
        await context.Response.WriteAsync(JsonSerializer.Serialize(result, JsonOptions));
    }
}
