using AppCore.Application.Features.AuditLogs;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints;

public class AuditLogsEndpoints : EndpointGroupBase
{
    public override string GroupName => "audit-logs";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<AuditLogDto>> List(
        IMediator mediator,
        ITenantContext tenantContext,
        int pageNumber = 1,
        int pageSize = 20,
        string? actorType = null,
        string? action = null,
        string? result = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var query = new GetAuditLogsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            TenantId = tenantContext.TenantId,
            ActorType = actorType,
            Action = action,
            Result = result,
            Search = search
        };

        return await mediator.Send<GetAuditLogsQuery, PagedResponse<AuditLogDto>>(query, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<AuditLogDetailDto>> GetById(
        IMediator mediator,
        ITenantContext tenantContext,
        Guid id,
        CancellationToken ct = default)
    {
        var result = await mediator.Send<GetAuditLogByIdQuery, BaseResult<AuditLogDetailDto>>(
            new GetAuditLogByIdQuery { Id = id }, ct);

        if (result.Success
            && result.Data is not null
            && !string.Equals(result.Data.TenantId, tenantContext.TenantId, StringComparison.OrdinalIgnoreCase))
        {
            return BaseResult<AuditLogDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy bản ghi audit"));
        }

        return result;
    }
}
