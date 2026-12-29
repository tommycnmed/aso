using AppCore.Application.Features.Connections;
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
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class ConnectionsEndpoints : EndpointGroupBase
{
    public override string GroupName => "connections";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapDelete(Delete, "{id:guid}");
        builder.MapPost(Test, "{id:guid}/test");
        builder.MapPost(Sync, "{id:guid}/sync");
        builder.MapPatch(SetStatus, "{id:guid}/status");
        builder.MapPost(Disconnect, "{id:guid}/disconnect");
        builder.MapPost(Preview, "{id:guid}/preview");
        builder.MapGet(RequestLogs, "{id:guid}/request-logs");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<ConnectionDto>> List(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 20,
        string? connectorType = null,
        CancellationToken ct = default)
        => await mediator.Send<GetConnectionsQuery, PagedResponse<ConnectionDto>>(new GetConnectionsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            ConnectorType = connectorType
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectionDto>> GetById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetConnectionByIdQuery, BaseResult<ConnectionDto>>(new GetConnectionByIdQuery { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<Guid>> Create(IMediator mediator, CreateConnectionCommand command, CancellationToken ct = default)
        => await mediator.Send<CreateConnectionCommand, BaseResult<Guid>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Update(IMediator mediator, Guid id, UpdateConnectionCommand command, CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<UpdateConnectionCommand, BaseResult<bool>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteConnectionCommand, BaseResult<bool>>(new DeleteConnectionCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectionTestResultDto>> Test(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<TestConnectionCommand, BaseResult<ConnectionTestResultDto>>(new TestConnectionCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SyncRunResultDto>> Sync(
        IMediator mediator,
        Guid id,
        TriggerConnectionSyncCommand? command = null,
        CancellationToken ct = default)
    {
        command ??= new TriggerConnectionSyncCommand();
        command.Id = id;
        return await mediator.Send<TriggerConnectionSyncCommand, BaseResult<SyncRunResultDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectionDto>> SetStatus(
        IMediator mediator,
        Guid id,
        SetConnectionStatusCommand command,
        CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<SetConnectionStatusCommand, BaseResult<ConnectionDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectionDto>> Disconnect(
        IMediator mediator,
        Guid id,
        CancellationToken ct = default)
        => await mediator.Send<DisconnectConnectionCommand, BaseResult<ConnectionDto>>(
            new DisconnectConnectionCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectionPreviewDto>> Preview(
        IMediator mediator,
        Guid id,
        CancellationToken ct = default)
        => await mediator.Send<PreviewConnectionDatasetsCommand, BaseResult<ConnectionPreviewDto>>(
            new PreviewConnectionDatasetsCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<List<ConnectorRequestLogDto>>> RequestLogs(
        IMediator mediator,
        Guid id,
        int limit = 200,
        CancellationToken ct = default)
        => await mediator.Send<GetConnectorRequestLogsQuery, BaseResult<List<ConnectorRequestLogDto>>>(
            new GetConnectorRequestLogsQuery { Id = id, Limit = limit }, ct);
}
