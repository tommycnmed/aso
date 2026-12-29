using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Viewer;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class ViewerEndpoints : EndpointGroupBase
{
    public override string GroupName => "dashboards";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(Dashboard, "{slug}").Produces<BaseResult<ViewerDashboardDto>>();
        builder.MapPost(ItemData, "{slug}/items/{itemId:guid}/data").Produces<BaseResult<TabularResult>>();
        builder.MapPost(FilterOptions, "{slug}/filters/{key}/options").Produces<BaseResult<List<FilterOptionDto>>>();
        builder.MapPost(ExportItem, "{slug}/items/{itemId:guid}/export").Produces(StatusCodes.Status200OK, contentType: "application/octet-stream");
        builder.MapGet(ItemAiCommentary, "{slug}/items/{itemId:guid}/ai-commentary").Produces<BaseResult<ViewerAiCommentaryDto>>();
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> ItemAiCommentary(IMediator mediator, string slug, Guid itemId, string? app = null, string? department = null,
        int limit = 10, CancellationToken ct = default)
        => Respond(await mediator.Send<GetViewerAiCommentaryQuery, BaseResult<ViewerAiCommentaryDto>>(new GetViewerAiCommentaryQuery
        {
            Slug = slug,
            ItemId = itemId,
            App = app,
            Department = department,
            Limit = limit,
        }, ct));

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> Dashboard(IMediator mediator, string slug, string? app = null, CancellationToken ct = default)
        => Respond(await mediator.Send<GetViewerDashboardQuery, BaseResult<ViewerDashboardDto>>(new GetViewerDashboardQuery(slug, app), ct));

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> ItemData(IMediator mediator, string slug, Guid itemId, ViewerItemDataCommand command, string? app = null,
        CancellationToken ct = default)
    {
        command.Slug = slug;
        command.ItemId = itemId;
        command.App = app;
        return Respond(await mediator.Send<ViewerItemDataCommand, BaseResult<TabularResult>>(command, ct));
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> FilterOptions(IMediator mediator, string slug, string key, ViewerFilterOptionsQuery query, string? app = null,
        CancellationToken ct = default)
    {
        query.Slug = slug;
        query.Key = key;
        query.App = app;
        return Respond(await mediator.Send<ViewerFilterOptionsQuery, BaseResult<List<FilterOptionDto>>>(query, ct));
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> ExportItem(IMediator mediator, HttpContext http, string slug, Guid itemId, ExportViewerItemCommand command,
        string format = "xlsx", string? app = null, CancellationToken ct = default)
    {
        command.Slug = slug;
        command.ItemId = itemId;
        command.Format = format;
        command.App = app;
        var result = await mediator.Send<ExportViewerItemCommand, BaseResult<ExportFileDto>>(command, ct);
        if (!result.Success)
            return Respond(result);
        http.Response.Headers["X-Export-Truncated"] = result.Data.Truncated ? "true" : "false";
        http.Response.Headers.AccessControlExposeHeaders = "Content-Disposition, X-Export-Truncated";
        return Results.File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
    }

    private static IResult Respond<T>(BaseResult<T> result)
    {
        if (result.Success)
            return Results.Ok(result);
        var status = result.Errors?.FirstOrDefault()?.ErrorCode switch
        {
            ErrorCode.NoPermission or ErrorCode.DashboardHidden => StatusCodes.Status403Forbidden,
            ErrorCode.NotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };
        return Results.Json(result, statusCode: status);
    }
}
