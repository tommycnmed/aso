using AppCore.Application.Features.Channels;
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

public class ChannelsEndpoints : EndpointGroupBase
{
    public override string GroupName => "channels";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapDelete(Delete, "{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<ChannelDto>> List(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => await mediator.Send<GetChannelsQuery, PagedResponse<ChannelDto>>(new GetChannelsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<ChannelDto>> GetById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetChannelByIdQuery, BaseResult<ChannelDto>>(new GetChannelByIdQuery { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<Guid>> Create(IMediator mediator, CreateChannelCommand command, CancellationToken ct = default)
        => await mediator.Send<CreateChannelCommand, BaseResult<Guid>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Update(IMediator mediator, Guid id, UpdateChannelCommand command, CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<UpdateChannelCommand, BaseResult<bool>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteChannelCommand, BaseResult<bool>>(new DeleteChannelCommand { Id = id }, ct);
}
