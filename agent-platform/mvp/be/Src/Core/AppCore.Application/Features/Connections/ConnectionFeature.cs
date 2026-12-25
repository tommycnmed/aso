using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Connections;

internal static class ConnectionMappingConfig
{
    private static readonly Lazy<object> _config = new(() =>
    {
        TypeAdapterConfig<Connection, ConnectionDto>.NewConfig()
            .Map(dest => dest.HasToken, src => src.AccessTokenEncrypted != null);
        return new();
    });

    internal static void EnsureRegistered() => _ = _config.Value;
}

public record ConnectionDto
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Name { get; set; } = null!;
    public string ConnectorType { get; set; } = null!;
    public string CredentialRef { get; set; } = null!;
    public string? SourceToken { get; set; }
    public bool? IncludeSheets { get; set; }
    public string? ExternalAccountName { get; set; }
    public bool HasToken { get; set; }
    public string[]? Scopes { get; set; }
    public bool SyncEnabled { get; set; }
    public int SyncFrequencyMinutes { get; set; }
    public DateTimeOffset? LastSyncAt { get; set; }
    public string LastSyncStatus { get; set; } = null!;
    public string HealthStatus { get; set; } = null!;
    public DateTimeOffset? LastHealthCheckAt { get; set; }
    public DateTimeOffset Created { get; set; }
}

public record GetConnectionsQuery : IRequest<PagedResponse<ConnectionDto>>
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? ConnectorType { get; set; }
}

public record GetConnectionByIdQuery : IRequest<BaseResult<ConnectionDto>>
{
    public Guid Id { get; set; }
}

public record CreateConnectionCommand : IRequest<BaseResult<Guid>>
{
    public Guid? SubTenantId { get; set; }
    public string Name { get; set; } = null!;
    public string ConnectorType { get; set; } = null!;
    public string CredentialRef { get; set; } = null!;
    public string? SourceToken { get; set; }
    public bool? IncludeSheets { get; set; }
    public string[]? Scopes { get; set; }
    public bool SyncEnabled { get; set; } = true;
    public int SyncFrequencyMinutes { get; set; } = 60;
}

public record UpdateConnectionCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Name { get; set; } = null!;
    public string ConnectorType { get; set; } = null!;
    public string CredentialRef { get; set; } = null!;
    public string? SourceToken { get; set; }
    public bool? IncludeSheets { get; set; }
    public string[]? Scopes { get; set; }
    public bool SyncEnabled { get; set; }
    public int SyncFrequencyMinutes { get; set; }
}

public record DeleteConnectionCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public class GetConnectionsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetConnectionsQuery, PagedResponse<ConnectionDto>>
{
    public async Task<PagedResponse<ConnectionDto>> Handle(GetConnectionsQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        System.Linq.Expressions.Expression<Func<Connection, bool>>? filter = x => !x.IsDeleted;

        if (!string.IsNullOrWhiteSpace(request.ConnectorType))
            filter = x => !x.IsDeleted && x.ConnectorType == request.ConnectorType;

        ConnectionMappingConfig.EnsureRegistered();
        var query = repo.GetQueryable(filter);
        return await PagingHelper.ToPagedResponseAsync<Connection, ConnectionDto>(
            query,
            q => q.OrderBy(x => x.Name),
            request.PageNumber,
            request.PageSize,
            ct);
    }
}

public class GetConnectionByIdHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetConnectionByIdQuery, BaseResult<ConnectionDto>>
{
    public async Task<BaseResult<ConnectionDto>> Handle(GetConnectionByIdQuery request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ConnectionDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        ConnectionMappingConfig.EnsureRegistered();
        return BaseResult<ConnectionDto>.Ok(entity.Adapt<ConnectionDto>());
    }
}

public class CreateConnectionHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext) : IRequestHandler<CreateConnectionCommand, BaseResult<Guid>>
{
    public async Task<BaseResult<Guid>> Handle(CreateConnectionCommand request, CancellationToken ct)
    {
        if (LarkSourceRef.ValidationError(request.ConnectorType, request.SourceToken) is { } sourceError)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.FieldDataInvalid, sourceError, "sourceToken"));

        var repo = uow.Repository<Connection>();
        var entity = new Connection
        {
            Id = Guid.NewGuid(),
            SubTenantId = request.SubTenantId,
            Name = request.Name,
            ConnectorType = request.ConnectorType,
            CredentialRef = request.CredentialRef,
            SourceToken = string.IsNullOrWhiteSpace(request.SourceToken) ? null : request.SourceToken.Trim(),
            IncludeSheets = request.IncludeSheets,
            Scopes = request.Scopes,
            SyncEnabled = false,
            SyncFrequencyMinutes = request.SyncFrequencyMinutes
        };

        await repo.AddAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "connection.created",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
                ["subTenantId"] = entity.SubTenantId?.ToString(),
                ["syncEnabled"] = entity.SyncEnabled,
                ["hasSourceToken"] = entity.SourceToken is not null,
            });

        return BaseResult<Guid>.Ok(entity.Id);
    }
}

public class UpdateConnectionHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext) : IRequestHandler<UpdateConnectionCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateConnectionCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));
        if (LarkSourceRef.ValidationError(request.ConnectorType, request.SourceToken) is { } sourceError)
            return BaseResult<bool>.Failure(new Error(ErrorCode.FieldDataInvalid, sourceError, "sourceToken"));

        entity.SubTenantId = request.SubTenantId;
        entity.Name = request.Name;
        entity.ConnectorType = request.ConnectorType;
        entity.CredentialRef = request.CredentialRef;
        entity.SourceToken = string.IsNullOrWhiteSpace(request.SourceToken) ? null : request.SourceToken.Trim();
        entity.IncludeSheets = request.IncludeSheets;
        entity.Scopes = request.Scopes;
        entity.SyncEnabled = ConnectionAuthGate.IsConnected(entity) && request.SyncEnabled;
        entity.SyncFrequencyMinutes = request.SyncFrequencyMinutes;

        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "connection.updated",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
                ["subTenantId"] = entity.SubTenantId?.ToString(),
                ["syncEnabled"] = entity.SyncEnabled,
                ["syncFrequencyMinutes"] = entity.SyncFrequencyMinutes,
                ["hasSourceToken"] = entity.SourceToken is not null,
            });

        return BaseResult<bool>.Ok(true);
    }
}

public class DeleteConnectionHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext) : IRequestHandler<DeleteConnectionCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteConnectionCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        await repo.SoftDeleteAsync(entity, "system", ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "connection.deleted",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
            });

        return BaseResult<bool>.Ok(true);
    }
}

public record ConnectionTestResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
}

public record SyncRunResultDto
{
    public List<Guid> JobIds { get; set; } = [];
    public int RecordsProcessed { get; set; }
    public int DatasetsSynced { get; set; }
    public bool Success { get; set; }
}

public record TestConnectionCommand : IRequest<BaseResult<ConnectionTestResultDto>>
{
    public Guid Id { get; set; }
}

public record TriggerConnectionSyncCommand : IRequest<BaseResult<SyncRunResultDto>>
{
    public Guid Id { get; set; }
    public List<Guid>? DatasetIds { get; set; }
}

public record SetConnectionStatusCommand : IRequest<BaseResult<ConnectionDto>>
{
    public Guid Id { get; set; }
    public string Status { get; set; } = null!;
}

public record DisconnectConnectionCommand : IRequest<BaseResult<ConnectionDto>>
{
    public Guid Id { get; set; }
}

public class TestConnectionHandler(IApplicationUnitOfWork uow, IDataConnectorRegistry connectors)
    : IRequestHandler<TestConnectionCommand, BaseResult<ConnectionTestResultDto>>
{
    public async Task<BaseResult<ConnectionTestResultDto>> Handle(TestConnectionCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ConnectionTestResultDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        var connector = connectors.Resolve(entity.ConnectorType);
        if (connector is null)
            return BaseResult<ConnectionTestResultDto>.Failure(
                new Error(ErrorCode.NotImplemented, $"Chưa hỗ trợ loại connector '{entity.ConnectorType}'."));

        if (!ConnectionAuthGate.IsConnected(entity))
            return BaseResult<ConnectionTestResultDto>.Failure(
                new Error(ErrorCode.BadRequest, ConnectionAuthGate.NotConnectedMessage));

        var result = await connector.TestAsync(entity, ct);

        entity.HealthStatus = result.HealthStatus ?? (result.Success ? "healthy" : "unhealthy");
        entity.LastHealthCheckAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(result.ExternalAccountName) && string.IsNullOrWhiteSpace(entity.ExternalAccountName))
            entity.ExternalAccountName = result.ExternalAccountName;
        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        return BaseResult<ConnectionTestResultDto>.Ok(new ConnectionTestResultDto
        {
            Success = result.Success,
            Message = result.Message,
        });
    }
}

public class TriggerConnectionSyncHandler(
    IApplicationUnitOfWork uow,
    ISyncRunner runner,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<TriggerConnectionSyncCommand, BaseResult<SyncRunResultDto>>
{
    public async Task<BaseResult<SyncRunResultDto>> Handle(TriggerConnectionSyncCommand request, CancellationToken ct)
    {
        var entity = await uow.Repository<Connection>().GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<SyncRunResultDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        if (!ConnectionAuthGate.IsConnected(entity))
            return BaseResult<SyncRunResultDto>.Failure(
                new Error(ErrorCode.BadRequest, ConnectionAuthGate.NotConnectedMessage));

        var summary = await runner.RunAsync(new SyncRunRequest(request.Id, request.DatasetIds, "manual"), ct);

        await audit.WriteAsync(
            "connection.sync_triggered",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
                ["datasetIds"] = request.DatasetIds?.Select(id => id.ToString()).ToArray(),
                ["datasetsSynced"] = summary.DatasetsSynced,
                ["recordsProcessed"] = summary.RecordsProcessed,
                ["success"] = summary.Success,
            });

        return BaseResult<SyncRunResultDto>.Ok(new SyncRunResultDto
        {
            JobIds = summary.JobIds.ToList(),
            RecordsProcessed = summary.RecordsProcessed,
            DatasetsSynced = summary.DatasetsSynced,
            Success = summary.Success,
        });
    }
}

public class SetConnectionStatusHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<SetConnectionStatusCommand, BaseResult<ConnectionDto>>
{
    public async Task<BaseResult<ConnectionDto>> Handle(SetConnectionStatusCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ConnectionDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        var enable = !string.Equals(request.Status, "paused", StringComparison.OrdinalIgnoreCase);
        if (enable && !ConnectionAuthGate.IsConnected(entity))
            return BaseResult<ConnectionDto>.Failure(
                new Error(ErrorCode.BadRequest, ConnectionAuthGate.NotConnectedMessage));

        entity.SyncEnabled = enable;
        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            entity.SyncEnabled ? "connection.resumed" : "connection.paused",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
                ["syncEnabled"] = entity.SyncEnabled,
            });

        ConnectionMappingConfig.EnsureRegistered();
        return BaseResult<ConnectionDto>.Ok(entity.Adapt<ConnectionDto>());
    }
}

public class DisconnectConnectionHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<DisconnectConnectionCommand, BaseResult<ConnectionDto>>
{
    public async Task<BaseResult<ConnectionDto>> Handle(DisconnectConnectionCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Connection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ConnectionDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        if (!ConnectionAuthGate.IsConnected(entity))
            return BaseResult<ConnectionDto>.Failure(
                new Error(ErrorCode.BadRequest, "Nguồn dữ liệu chưa được kết nối — không có gì để ngắt."));

        entity.AccessTokenEncrypted = null;
        entity.RefreshTokenEncrypted = null;
        entity.TokenExpiresAt = null;
        entity.ExternalAccountName = null;
        entity.SyncEnabled = false;
        entity.HealthStatus = "unknown";
        entity.LastHealthCheckAt = null;

        await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "connection.disconnected",
            "connections",
            entity.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["name"] = entity.Name,
                ["connectorType"] = entity.ConnectorType,
                ["syncEnabled"] = entity.SyncEnabled,
            });

        ConnectionMappingConfig.EnsureRegistered();
        return BaseResult<ConnectionDto>.Ok(entity.Adapt<ConnectionDto>());
    }
}

public record ConnectionPreviewDatasetDto
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public bool IsExisting { get; set; }
}

public record ConnectionPreviewDto
{
    public List<ConnectionPreviewDatasetDto> Datasets { get; set; } = [];
}

public record PreviewConnectionDatasetsCommand : IRequest<BaseResult<ConnectionPreviewDto>>
{
    public Guid Id { get; set; }
}

public record ConnectorRequestLogDto
{
    public Guid Id { get; set; }
    public string Method { get; set; } = null!;
    public string Path { get; set; } = null!;
    public int? StatusCode { get; set; }
    public string? ResultCode { get; set; }
    public string? ErrorMessage { get; set; }
    public bool Success { get; set; }
    public int DurationMs { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
}

public record GetConnectorRequestLogsQuery : IRequest<BaseResult<List<ConnectorRequestLogDto>>>
{
    public Guid Id { get; set; }
    public int Limit { get; set; } = 200;
}

public class PreviewConnectionDatasetsHandler(IApplicationUnitOfWork uow, IDataConnectorRegistry connectors)
    : IRequestHandler<PreviewConnectionDatasetsCommand, BaseResult<ConnectionPreviewDto>>
{
    public async Task<BaseResult<ConnectionPreviewDto>> Handle(PreviewConnectionDatasetsCommand request, CancellationToken ct)
    {
        var entity = await uow.Repository<Connection>().GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<ConnectionPreviewDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        var connector = connectors.Resolve(entity.ConnectorType);
        if (connector is null)
            return BaseResult<ConnectionPreviewDto>.Failure(
                new Error(ErrorCode.NotImplemented, $"Chưa hỗ trợ loại connector '{entity.ConnectorType}'."));

        try
        {
            var discovered = await connector.DiscoverAsync(entity, ct);

            var existingCodes = await uow.Repository<DataDataset>()
                .GetQueryable(x => x.ConnectionId == entity.Id)
                .Select(x => x.Code)
                .ToListAsync(ct);
            var existing = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);

            return BaseResult<ConnectionPreviewDto>.Ok(new ConnectionPreviewDto
            {
                Datasets = discovered.Select(d => new ConnectionPreviewDatasetDto
                {
                    Code = d.Code,
                    Name = d.Name,
                    Kind = d.Kind,
                    IsExisting = existing.Contains(d.Code),
                }).ToList(),
            });
        }
        catch (Exception ex)
        {
            return BaseResult<ConnectionPreviewDto>.Failure(new Error(ErrorCode.BadRequest, ex.Message));
        }
    }
}

public class GetConnectorRequestLogsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetConnectorRequestLogsQuery, BaseResult<List<ConnectorRequestLogDto>>>
{
    public async Task<BaseResult<List<ConnectorRequestLogDto>>> Handle(GetConnectorRequestLogsQuery request, CancellationToken ct)
    {
        var entity = await uow.Repository<Connection>().GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<List<ConnectorRequestLogDto>>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        var logs = await uow.Repository<ConnectorRequestLog>()
            .GetQueryable(x => x.ConnectionId == entity.Id)
            .OrderByDescending(x => x.RequestedAt)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .ToListAsync(ct);

        return BaseResult<List<ConnectorRequestLogDto>>.Ok(logs.Select(l => new ConnectorRequestLogDto
        {
            Id = l.Id,
            Method = l.Method,
            Path = l.Path,
            StatusCode = l.StatusCode,
            ResultCode = l.ResultCode,
            ErrorMessage = l.ErrorMessage,
            Success = l.Success,
            DurationMs = l.DurationMs,
            RequestedAt = l.RequestedAt,
        }).ToList());
    }
}

public static class ConnectionAuthGate
{
    public static bool IsConnected(Connection connection) =>
        !string.IsNullOrWhiteSpace(connection.AccessTokenEncrypted);

    public const string NotConnectedMessage =
        "Nguồn dữ liệu chưa được kết nối — hãy bấm Kết nối để đăng nhập TikTok/Lark trước.";
}
