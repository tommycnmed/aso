using AppCore.Application.Features.SubTenants;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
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

namespace AppCore.WebApi.Endpoints.Tenants;

public class SubTenantsEndpoints : EndpointGroupBase
{
    public override string GroupName => "sub-tenants";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapDelete(Delete, "{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<PagedResponse<SubTenantDto>> List(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken ct = default)
        => await mediator.Send<GetSubTenantsQuery, PagedResponse<SubTenantDto>>(new GetSubTenantsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            Status = status
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<SubTenantDto>> GetById(
        IMediator mediator,
        IUserService userService,
        IAuthenticatedUserService currentUser,
        Guid id,
        CancellationToken ct = default)
    {
        var (allowed, fullAccess, ownSubTenantId) = await ResolveAccessAsync(currentUser, userService);
        if (!allowed || (!fullAccess && ownSubTenantId != id))
            return BaseResult<SubTenantDto>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem công ty con này."));

        return await mediator.Send<GetSubTenantByIdQuery, BaseResult<SubTenantDto>>(new GetSubTenantByIdQuery { Id = id }, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<Guid>> Create(IMediator mediator, CreateSubTenantCommand command, CancellationToken ct = default)
        => await mediator.Send<CreateSubTenantCommand, BaseResult<Guid>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<bool>> Update(
        IMediator mediator,
        IUserService userService,
        IAuthenticatedUserService currentUser,
        Guid id,
        UpdateSubTenantCommand command,
        CancellationToken ct = default)
    {
        var (allowed, fullAccess, ownSubTenantId) = await ResolveAccessAsync(currentUser, userService);
        if (!allowed || (!fullAccess && ownSubTenantId != id))
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền cập nhật công ty con này."));

        command.Id = id;
        command.KeepCode = !fullAccess;
        return await mediator.Send<UpdateSubTenantCommand, BaseResult<bool>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteSubTenantCommand, BaseResult<bool>>(new DeleteSubTenantCommand { Id = id }, ct);

    private static async Task<(bool Allowed, bool FullAccess, Guid? OwnSubTenantId)> ResolveAccessAsync(
        IAuthenticatedUserService currentUser,
        IUserService userService)
    {
        var isTenantAdmin = (await currentUser.GetUserRoles())
            .Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);
        if (isTenantAdmin)
            return (true, true, null);

        var result = await userService.GetCurrentUserAsync();
        var me = result.Success ? result.Data : null;
        var isSubTenantAdmin = me is not null
            && string.Equals(me.Role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase)
            && me.SubTenantId is not null;

        return isSubTenantAdmin ? (true, false, me!.SubTenantId) : (false, false, null);
    }
}
