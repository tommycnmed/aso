using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Connectors;

public record GetConnectorAuthUrlQuery : IRequest<BaseResult<ConnectorAuthUrlResult>>
{
    public string ConnectorType { get; set; } = null!;

    public Guid ConnectionId { get; set; }
}

public class GetConnectorAuthUrlHandler(
    IApplicationUnitOfWork uow,
    IDataConnectorRegistry registry,
    IConnectorAuthFlowOptions flowOptions)
    : IRequestHandler<GetConnectorAuthUrlQuery, BaseResult<ConnectorAuthUrlResult>>
{
    public async Task<BaseResult<ConnectorAuthUrlResult>> Handle(GetConnectorAuthUrlQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ConnectorType))
            return BaseResult<ConnectorAuthUrlResult>.Failure(new Error(ErrorCode.BadRequest, "Thiếu loại connector."));

        var connection = await uow.Repository<Connection>().GetByIdAsync(request.ConnectionId, ct);
        if (connection is null || connection.IsDeleted)
            return BaseResult<ConnectorAuthUrlResult>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        var provider = registry.ResolveAuth(connection.ConnectorType);
        if (provider is null || !Matches(request.ConnectorType, connection.ConnectorType))
            return BaseResult<ConnectorAuthUrlResult>.Failure(
                new Error(ErrorCode.NotImplemented, $"Chưa hỗ trợ loại connector '{request.ConnectorType}'."));

        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var redirectUri = BuildCallbackUri(flowOptions, provider.ConnectorType);
        var urlResult = provider.BuildAuthUrl(state, redirectUri);
        if (!urlResult.Configured)
            return BaseResult<ConnectorAuthUrlResult>.Ok(urlResult);

        await uow.Repository<ConnectorAuthState>().AddAsync(new ConnectorAuthState
        {
            Id = Guid.NewGuid(),
            TenantId = connection.TenantId,
            ConnectionId = connection.Id,
            ConnectorType = provider.ConnectorType,
            State = state,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(Math.Max(5, flowOptions.StateLifetimeMinutes)),
        }, ct);
        await uow.SaveChangesAsync();

        return BaseResult<ConnectorAuthUrlResult>.Ok(urlResult);
    }

    private static bool Matches(string requested, string connectionType)
        => connectionType.Equals(requested, StringComparison.OrdinalIgnoreCase)
           || connectionType.StartsWith(requested + "_", StringComparison.OrdinalIgnoreCase);

    internal static string BuildCallbackUri(IConnectorAuthFlowOptions flowOptions, string connectorType)
        => $"{flowOptions.PublicApiUrl.TrimEnd('/')}/api/connectors/{connectorType}/callback";
}

public record HandleConnectorCallbackQuery : IRequest<BaseResult<string>>
{
    public string ConnectorType { get; set; } = null!;
    public string? State { get; set; }
    public string? Code { get; set; }
    public string? Error { get; set; }
}

public class HandleConnectorCallbackHandler(
    IApplicationUnitOfWork uow,
    IDataConnectorRegistry registry,
    IConnectorAuthFlowOptions flowOptions,
    ITenantContext tenantContext,
    IAuditLogService audit)
    : IRequestHandler<HandleConnectorCallbackQuery, BaseResult<string>>
{
    public async Task<BaseResult<string>> Handle(HandleConnectorCallbackQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.State))
            return Redirect(false, "Thiếu tham số state — không thể xác minh phiên kết nối.");

        var stateRepo = uow.Repository<ConnectorAuthState>();
        var stateRow = await stateRepo
            .GetQueryable(x => x.State == request.State)
            .FirstOrDefaultAsync(ct);

        if (stateRow is null || stateRow.IsDeleted)
            return Redirect(false, "Phiên kết nối không hợp lệ hoặc đã bị xoá.");
        if (stateRow.UsedAt is not null)
            return Redirect(false, "Phiên kết nối đã được sử dụng — hãy bấm Kết nối lại.");
        if (stateRow.ExpiresAt <= DateTimeOffset.UtcNow)
            return Redirect(false, "Phiên kết nối đã hết hạn — hãy bấm Kết nối lại.");
        if (!string.IsNullOrWhiteSpace(request.Error))
        {
            await MarkStateUsedAsync(stateRow, stateRepo, ct);
            return Redirect(false, request.Error == "access_denied"
                ? "Bạn đã từ chối cấp quyền truy cập cho ứng dụng."
                : $"Nguồn trả về lỗi: {request.Error}");
        }
        if (string.IsNullOrWhiteSpace(request.Code))
            return Redirect(false, "Nguồn không trả về authorization code.");

        tenantContext.Clear();
        tenantContext.SetTenant(stateRow.TenantId, null);

        var connectionRepo = uow.Repository<Connection>();
        var connection = await connectionRepo.GetByIdAsync(stateRow.ConnectionId, ct);
        if (connection is null || connection.IsDeleted)
            return Redirect(false, "Không tìm thấy nguồn dữ liệu cần kết nối.");

        var provider = registry.ResolveAuth(connection.ConnectorType);
        if (provider is null || !provider.IsConfigured)
            return Redirect(false, $"BE chưa cấu hình app {connection.ConnectorType}.");

        await MarkStateUsedAsync(stateRow, stateRepo, ct);

        try
        {
            var redirectUri = GetConnectorAuthUrlHandler.BuildCallbackUri(flowOptions, provider.ConnectorType);
            var exchange = await provider.ExchangeCodeAsync(request.Code!, redirectUri, ct);
            if (!exchange.Success)
                return Redirect(false, exchange.Error ?? "Đổi authorization code lấy token thất bại.");

            connection.AccessTokenEncrypted = exchange.AccessToken;
            if (!string.IsNullOrWhiteSpace(exchange.RefreshToken))
                connection.RefreshTokenEncrypted = exchange.RefreshToken;
            connection.TokenExpiresAt = exchange.ExpiresAt;
            if (!string.IsNullOrWhiteSpace(exchange.AccountName))
                connection.ExternalAccountName = exchange.AccountName;
            connection.HealthStatus = "healthy";
            connection.LastHealthCheckAt = DateTimeOffset.UtcNow;
            await connectionRepo.UpdateAsync(connection, ct);
            await uow.SaveChangesAsync();

            await audit.WriteAsync(
                "connection.oauth_connected",
                "connections",
                connection.Id.ToString(),
                "tenant",
                stateRow.TenantId,
                input: new Dictionary<string, object?>
                {
                    ["name"] = connection.Name,
                    ["connectorType"] = connection.ConnectorType,
                    ["accountName"] = connection.ExternalAccountName,
                });

            return Redirect(true, null, connection.Id);
        }
        catch (Exception ex)
        {
            return Redirect(false, $"Kết nối thất bại: {ex.Message}");
        }
    }

    private async Task MarkStateUsedAsync(
        ConnectorAuthState stateRow,
        IGenericRepository<ConnectorAuthState> stateRepo,
        CancellationToken ct)
    {
        stateRow.UsedAt = DateTimeOffset.UtcNow;
        await stateRepo.UpdateAsync(stateRow, ct);
        await uow.SaveChangesAsync();
    }

    private BaseResult<string> Redirect(bool success, string? message, Guid? connectionId = null)
    {
        var url = $"{flowOptions.TenantConsoleUrl.TrimEnd('/')}/data-hub?tab=sources&connect={(success ? "success" : "error")}";
        if (connectionId is Guid id)
            url += $"&connectionId={id}";
        if (!string.IsNullOrWhiteSpace(message))
            url += $"&message={Uri.EscapeDataString(message)}";
        return BaseResult<string>.Ok(url);
    }
}
