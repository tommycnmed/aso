using AppCore.Application.Features.Agents;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class AgentsEndpoints : EndpointGroupBase
{
    public override string GroupName => "agents";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(GetCatalog, "catalog");

        builder.MapGet(GetConnections, "connections");
        builder.MapPost(CreateConnection, "connections");
        builder.MapPut(UpdateConnection, "connections/{id:guid}");
        builder.MapDelete(DeleteConnection, "connections/{id:guid}");
        builder.MapPost(TestConnection, "connections/{id:guid}/test");

        builder.MapGet(GetEffective, "effective");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<List<AiProviderPresetDto>>> GetCatalog(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<GetAiProviderCatalogQuery, BaseResult<List<AiProviderPresetDto>>>(
            new GetAiProviderCatalogQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<List<AiConnectionDto>>> GetConnections(
        IMediator mediator,
        Guid? subTenantId = null,
        string? departmentCode = null,
        CancellationToken ct = default)
        => await mediator.Send<GetAiConnectionsQuery, BaseResult<List<AiConnectionDto>>>(
            new GetAiConnectionsQuery { SubTenantId = subTenantId, DepartmentCode = departmentCode }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<Guid>> CreateConnection(
        IMediator mediator,
        CreateAiConnectionCommand command,
        CancellationToken ct = default)
        => await mediator.Send<CreateAiConnectionCommand, BaseResult<Guid>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> UpdateConnection(
        IMediator mediator,
        Guid id,
        UpdateAiConnectionCommand command,
        CancellationToken ct = default)
    {
        command.Id = id;
        return await mediator.Send<UpdateAiConnectionCommand, BaseResult<bool>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<bool>> DeleteConnection(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteAiConnectionCommand, BaseResult<bool>>(new DeleteAiConnectionCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<AiConnectionTestResultDto>> TestConnection(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<TestAiConnectionCommand, BaseResult<AiConnectionTestResultDto>>(
            new TestAiConnectionCommand { Id = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<EffectiveAiConfigDto>> GetEffective(
        IMediator mediator,
        Guid? subTenantId = null,
        string? departmentCode = null,
        CancellationToken ct = default)
        => await mediator.Send<GetEffectiveAiConfigQuery, BaseResult<EffectiveAiConfigDto>>(
            new GetEffectiveAiConfigQuery { SubTenantId = subTenantId, DepartmentCode = departmentCode }, ct);
}
