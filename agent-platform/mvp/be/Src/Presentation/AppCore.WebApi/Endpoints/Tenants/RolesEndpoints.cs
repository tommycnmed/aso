using AppCore.Application.Features.Roles;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class RolesEndpoints : EndpointGroupBase
{
    public override string GroupName => "roles";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapDelete(Delete, "{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<RoleDto>> List(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => await mediator.Send<GetRolesQuery, PagedResponse<RoleDto>>(new GetRolesQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<RoleDto>> GetById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetRoleByIdQuery, BaseResult<RoleDto>>(new GetRoleByIdQuery { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<Guid>> Create(IMediator mediator, CreateRoleCommand command, CancellationToken ct = default)
        => await mediator.Send<CreateRoleCommand, BaseResult<Guid>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Update(IMediator mediator, Guid id, UpdateRoleCommand command, CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<UpdateRoleCommand, BaseResult<bool>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteRoleCommand, BaseResult<bool>>(new DeleteRoleCommand { Id = id }, ct);
}
