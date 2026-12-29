using AppCore.Application.Features.Dashboard;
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

public class DashboardEndpoints : EndpointGroupBase
{
    public override string GroupName => "dashboard";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(GetOverview, "overview");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<DashboardOverviewDto>> GetOverview(
        IMediator mediator,
        string? period = null,
        Guid? subTenantId = null,
        CancellationToken ct = default)
        => await mediator.Send<GetDashboardOverviewQuery, BaseResult<DashboardOverviewDto>>(
            new GetDashboardOverviewQuery
            {
                Period = string.IsNullOrWhiteSpace(period) ? "30d" : period!,
                SubTenantId = subTenantId,
            }, ct);
}
