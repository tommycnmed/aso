using AppCore.Application.Features.Connectors;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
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

public class ConnectorsEndpoints : EndpointGroupBase
{
    public override string GroupName => "connectors";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(AuthUrl, "{connectorType}/auth-url");
        builder.MapGet(Callback, "{connectorType}/callback");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ConnectorAuthUrlResult>> AuthUrl(
        IMediator mediator,
        string connectorType,
        Guid connectionId,
        CancellationToken ct = default)
        => await mediator.Send<GetConnectorAuthUrlQuery, BaseResult<ConnectorAuthUrlResult>>(
            new GetConnectorAuthUrlQuery { ConnectorType = connectorType, ConnectionId = connectionId }, ct);

    public async Task<IResult> Callback(
        IMediator mediator,
        string connectorType,
        string? code = null,
        string? state = null,
        string? error = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send<HandleConnectorCallbackQuery, BaseResult<string>>(
            new HandleConnectorCallbackQuery
            {
                ConnectorType = connectorType,
                Code = code,
                State = state,
                Error = error,
            }, ct);

        return Results.Redirect(result.Success && !string.IsNullOrWhiteSpace(result.Data) ? result.Data : "/");
    }
}
