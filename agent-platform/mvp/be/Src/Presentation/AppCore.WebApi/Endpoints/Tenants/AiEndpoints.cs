using AppCore.Application.Features.AiChat;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class AiEndpoints : EndpointGroupBase
{
    public override string GroupName => "ai";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(GetChatThread, "chat/thread");
        builder.MapGet(GetChatSessions, "chat/sessions");
        builder.MapDelete(DeleteChatSession, "chat/sessions/{id:guid}");
        builder.MapPost(SendChatMessage, "chat");
        builder.MapGet(GetWidgetCommentary, "commentary");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<AiChatThreadDto>> GetChatThread(
        IMediator mediator,
        string contextType,
        string contextKey,
        Guid? threadId = null,
        Guid? subTenantId = null,
        string? departmentCode = null,
        CancellationToken ct = default)
        => await mediator.Send<GetAiChatThreadQuery, BaseResult<AiChatThreadDto>>(
            new GetAiChatThreadQuery
            {
                ContextType = contextType,
                ContextKey = contextKey,
                ThreadId = threadId,
                SubTenantId = subTenantId,
                DepartmentCode = departmentCode,
            }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<List<AiChatSessionDto>>> GetChatSessions(
        IMediator mediator,
        string? contextType = null,
        CancellationToken ct = default)
        => await mediator.Send<GetAiChatSessionsQuery, BaseResult<List<AiChatSessionDto>>>(
            new GetAiChatSessionsQuery
            {
                ContextType = string.IsNullOrWhiteSpace(contextType) ? "dashboard" : contextType!,
            }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<bool>> DeleteChatSession(
        IMediator mediator,
        Guid id,
        CancellationToken ct = default)
        => await mediator.Send<DeleteAiChatSessionCommand, BaseResult<bool>>(
            new DeleteAiChatSessionCommand { ThreadId = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<AiChatSendResultDto>> SendChatMessage(
        IMediator mediator,
        SendAiChatMessageRequest request,
        CancellationToken ct = default)
        => await mediator.Send<SendAiChatMessageCommand, BaseResult<AiChatSendResultDto>>(
            new SendAiChatMessageCommand
            {
                ContextType = request.ContextType,
                ContextKey = request.ContextKey,
                ThreadId = request.ThreadId,
                Period = request.Period,
                SubTenantId = request.SubTenantId,
                DepartmentCode = request.DepartmentCode,
                Snapshot = request.Snapshot?.GetRawText(),
                Message = request.Message ?? string.Empty,
            }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<AiWidgetCommentaryDto?>> GetWidgetCommentary(
        IMediator mediator,
        string widgetKey,
        string? period = null,
        Guid? subTenantId = null,
        string? departmentCode = null,
        CancellationToken ct = default)
        => await mediator.Send<GetAiWidgetCommentaryQuery, BaseResult<AiWidgetCommentaryDto?>>(
            new GetAiWidgetCommentaryQuery
            {
                WidgetKey = widgetKey,
                Period = period,
                SubTenantId = subTenantId,
                DepartmentCode = departmentCode,
            }, ct);

    public record SendAiChatMessageRequest
    {
        public string ContextType { get; set; } = "widget";

        public string ContextKey { get; set; } = null!;

        public Guid? ThreadId { get; set; }

        public string? Period { get; set; }
        public Guid? SubTenantId { get; set; }
        public string? DepartmentCode { get; set; }

        public JsonElement? Snapshot { get; set; }

        public string Message { get; set; } = null!;
    }
}
