using AppCore.Application.Features.Organization;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class OrganizationEndpoints : EndpointGroupBase
{
    public override string GroupName => "organization";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(GetTree, "tree");
        builder.MapGet(GetTenantProfile, "tenant");
        builder.MapPut(UpdateTenantProfile, "tenant");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<OrgTreeItemDto>> GetTree(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<GetOrgTreeQuery, BaseResult<OrgTreeItemDto>>(new GetOrgTreeQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<TenantProfileDto>> GetTenantProfile(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<GetTenantProfileQuery, BaseResult<TenantProfileDto>>(new GetTenantProfileQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> UpdateTenantProfile(
        IMediator mediator,
        UpdateTenantProfileCommand command,
        CancellationToken ct = default)
        => await mediator.Send<UpdateTenantProfileCommand, BaseResult<bool>>(command, ct);
}
