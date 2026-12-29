using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Features.Mcp;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class McpEndpoints : EndpointGroupBase
{
    public override string GroupName => "mcp";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(Me, "me");
        builder.MapGet(Catalog, "catalog");
        builder.MapGet(DescribeModel, "models/{id:guid}");
        builder.MapPost(Query, "models/{id:guid}/query");
        builder.MapPost(BuildDashboard, "dashboards");
        builder.MapGet(MyDashboards, "dashboards");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<McpDashboardResultDto>> BuildDashboard(IMediator mediator, McpBuildDashboardCommand command,
        CancellationToken ct = default)
        => await mediator.Send<McpBuildDashboardCommand, BaseResult<McpDashboardResultDto>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<System.Collections.Generic.List<McpDashboardListItemDto>>> MyDashboards(IMediator mediator,
        CancellationToken ct = default)
        => await mediator.Send<McpListDashboardsQuery, BaseResult<System.Collections.Generic.List<McpDashboardListItemDto>>>(
            new McpListDashboardsQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<McpMeDto>> Me(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<GetMcpMeQuery, BaseResult<McpMeDto>>(new GetMcpMeQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<McpCatalogDto>> Catalog(IMediator mediator, string? q = null, CancellationToken ct = default)
        => await mediator.Send<GetMcpCatalogQuery, BaseResult<McpCatalogDto>>(new GetMcpCatalogQuery(q), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<McpModelDescriptionDto>> DescribeModel(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetMcpModelQuery, BaseResult<McpModelDescriptionDto>>(new GetMcpModelQuery(id), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<TabularResult>> Query(IMediator mediator, Guid id, QuerySpec spec, CancellationToken ct = default)
        => await mediator.Send<McpQueryCommand, BaseResult<TabularResult>>(new McpQueryCommand { ModelId = id, Spec = spec }, ct);
}
