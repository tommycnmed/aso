using AppCore.Application.Features.DashboardStudio.Apps;
using AppCore.Application.Features.DashboardStudio.Assets;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class PublicDashboardAssetEndpoints : EndpointGroupBase
{
    public override string GroupName => "public";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(Asset, "assets/{tenantId}/{file}");
    }

    public async Task<IResult> Asset(IMediator mediator, HttpContext http, string tenantId, string file, CancellationToken ct = default)
    {
        var result = await mediator.Send<GetPublicAssetQuery, BaseResult<PublicAssetDto>>(new GetPublicAssetQuery(tenantId, file), ct);
        if (!result.Success)
            return Results.NotFound();
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        http.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; img-src data:";
        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.Stream(result.Data.Content, result.Data.ContentType);
    }
}

public class MyDashboardEndpoints : EndpointGroupBase
{
    public override string GroupName => "me";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(MyApps, "apps");
        builder.MapGet(MyAppMenu, "apps/{code}/menu");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<List<MyAppGroupDto>>> MyApps(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<GetMyAppsQuery, BaseResult<List<MyAppGroupDto>>>(new GetMyAppsQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<List<MenuNodeDto>>> MyAppMenu(IMediator mediator, string code, CancellationToken ct = default)
        => await mediator.Send<GetMyAppMenuQuery, BaseResult<List<MenuNodeDto>>>(new GetMyAppMenuQuery(code), ct);
}
