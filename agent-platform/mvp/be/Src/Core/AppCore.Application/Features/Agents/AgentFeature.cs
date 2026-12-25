using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Agents;

public record AiProviderModelDto
{
    public string Id { get; init; } = null!;
    public string Label { get; init; } = null!;
}

public record AiProviderPresetDto
{
    public string Code { get; init; } = null!;
    public string DisplayName { get; init; } = null!;
    public string Protocol { get; init; } = null!;
    public string BaseUrl { get; init; } = null!;
    public string? DocsUrl { get; init; }
    public string? DefaultModel { get; init; }
    public string? ApiKeyHint { get; init; }
    public bool KeyOptional { get; init; }
    public string? Note { get; init; }
    public List<AiProviderModelDto> Models { get; init; } = [];
}

public record AiConnectionDto
{
    public Guid Id { get; init; }
    public string Label { get; init; } = null!;
    public string ProviderCode { get; init; } = null!;
    public string ProviderName { get; init; } = null!;
    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public string ScopeLabel { get; init; } = null!;
    public string BaseUrl { get; init; } = null!;
    public string? BaseUrlOverride { get; init; }
    public string? DefaultModel { get; init; }
    public string? ApiKeyHint { get; init; }
    public bool HasApiKey { get; init; }
    public bool IsEnabled { get; init; }
    public bool IsManageable { get; init; }
    public bool IsInherited { get; init; }
    public DateTimeOffset? LastTestedAtUtc { get; init; }
    public string? LastTestStatus { get; init; }
    public string? LastTestMessage { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public record AiConnectionTestResultDto
{
    public bool Success { get; init; }
    public int LatencyMs { get; init; }
    public string? Model { get; init; }
    public string Message { get; init; } = null!;
}

public record EffectiveAiConfigDto
{
    public bool IsConfigured { get; init; }
    public string Source { get; init; } = "stub";
    public string SourceLabel { get; init; } = null!;
    public string? ProviderCode { get; init; }
    public string? ProviderName { get; init; }
    public string? Protocol { get; init; }
    public string? Model { get; init; }
    public Guid? ConnectionId { get; init; }
    public string? ConnectionLabel { get; init; }
    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public string? DepartmentLabel { get; init; }
}

internal sealed record AgentAccessScope(
    string Role,
    Guid? SubTenantId,
    string? DepartmentCode,
    bool Unrestricted,
    bool CanManage)
{
    internal bool IsSubTenantAdmin =>
        string.Equals(Role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase);

    internal bool IsDepartmentManager =>
        string.Equals(Role, TenantLocalRoleTypes.DepartmentManager, StringComparison.OrdinalIgnoreCase);

    internal bool CanManageScope(Guid? subTenantId, string? departmentCode)
    {
        if (!CanManage)
            return false;
        if (Unrestricted)
            return true;
        if (subTenantId != SubTenantId)
            return false;
        return !IsDepartmentManager
               || string.Equals(departmentCode, DepartmentCode, StringComparison.OrdinalIgnoreCase);
    }

    internal bool CanViewScope(Guid? subTenantId, string? departmentCode)
    {
        if (Unrestricted)
            return true;

        var subVisible = subTenantId == SubTenantId || subTenantId is null;
        if (!subVisible)
            return false;

        if (IsSubTenantAdmin)
            return true;

        return string.IsNullOrWhiteSpace(departmentCode)
               || string.Equals(departmentCode, DepartmentCode, StringComparison.OrdinalIgnoreCase);
    }
}

internal static class AgentScopeResolver
{
    internal static async Task<AgentAccessScope> ResolveAsync(
        IUserService userService,
        IAuthenticatedUserService authenticatedUser)
    {
        var roles = await authenticatedUser.GetUserRoles();
        if (roles.Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase))
            return new AgentAccessScope("TenantAdmin", null, null, Unrestricted: true, CanManage: true);

        var me = await ResolveCurrentUserAsync(userService);
        var role = me?.Role ?? TenantLocalRoleTypes.Member;

        if (string.Equals(role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase))
            return new AgentAccessScope(role, me?.SubTenantId, null, Unrestricted: false, CanManage: true);

        if (string.Equals(role, TenantLocalRoleTypes.DepartmentManager, StringComparison.OrdinalIgnoreCase))
            return new AgentAccessScope(role, me?.SubTenantId, me?.DepartmentCode, Unrestricted: false, CanManage: true);

        return new AgentAccessScope(TenantLocalRoleTypes.Member, me?.SubTenantId, me?.DepartmentCode, Unrestricted: false, CanManage: false);
    }

    internal static async Task<User?> ResolveCurrentUserAsync(IUserService userService)
    {
        var result = await userService.GetCurrentUserAsync();
        return result.Success ? result.Data : null;
    }

    internal static (Guid? SubTenantId, string? DepartmentCode, Error? Error) ResolveTargetScope(
        AgentAccessScope scope,
        Guid? requestedSubTenantId,
        string? requestedDepartmentCode)
    {
        if (!DepartmentEnums.IsValidOrEmpty(requestedDepartmentCode))
            return (null, null, new Error(ErrorCode.BadRequest, "Phòng ban không hợp lệ."));

        var departmentCode = DepartmentEnums.Normalize(requestedDepartmentCode);

        if (scope.Unrestricted)
            return (requestedSubTenantId, departmentCode, null);

        if (scope.IsDepartmentManager)
        {
            if (string.IsNullOrWhiteSpace(scope.DepartmentCode))
                return (null, null, new Error(ErrorCode.AuthAccessDenied, "Hồ sơ của bạn chưa gắn phòng ban nên không thể tự cấu hình AI."));
            if (requestedSubTenantId is not null && requestedSubTenantId != scope.SubTenantId)
                return (null, null, new Error(ErrorCode.AuthAccessDenied, "Chỉ được cấu hình AI trong phòng ban của bạn."));
            if (!string.IsNullOrWhiteSpace(requestedDepartmentCode)
                && !string.Equals(DepartmentEnums.Normalize(requestedDepartmentCode), scope.DepartmentCode, StringComparison.OrdinalIgnoreCase))
                return (null, null, new Error(ErrorCode.AuthAccessDenied, "Chỉ được cấu hình AI cho phòng ban của bạn."));
            return (scope.SubTenantId, scope.DepartmentCode, null);
        }

        if (requestedSubTenantId is not null && requestedSubTenantId != scope.SubTenantId)
            return (null, null, new Error(ErrorCode.AuthAccessDenied, "Chỉ được cấu hình AI trong công ty con của bạn."));
        return (scope.SubTenantId, departmentCode, null);
    }

    internal static Error? EnsureCanManage(AgentAccessScope scope)
        => scope.CanManage
            ? null
            : new Error(ErrorCode.AuthAccessDenied, "Bạn không có quyền cấu hình AI. Liên hệ quản trị viên doanh nghiệp.");
}

internal sealed record ResolvedAiConfig
{
    public string ProviderCode { get; init; } = null!;
    public string Protocol { get; init; } = null!;
    public string BaseUrl { get; init; } = null!;
    public string? ApiKey { get; init; }
    public string Model { get; init; } = null!;
    public Guid ConnectionId { get; init; }
    public string ConnectionLabel { get; init; } = null!;
}

internal static class AiConfigResolver
{
    internal static List<(Guid? SubAccepted, string? Dept)> BuildScopeChain(Guid? subTenantId, string? departmentCode)
    {
        var dept = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode.Trim();
        var scopes = new List<(Guid?, string?)> { (subTenantId, dept) };
        if (dept is not null) scopes.Add((subTenantId, null));
        if (subTenantId is not null) scopes.Add((null, dept));
        if (subTenantId is not null || dept is not null) scopes.Add((null, null));
        return scopes.Distinct().ToList();
    }

    internal static async Task<ResolvedAiConfig?> ResolveAsync(
        IApplicationUnitOfWork uow,
        IAiCredentialProtector protector,
        Guid? subTenantId,
        string? departmentCode,
        CancellationToken ct)
    {
        var scopes = BuildScopeChain(subTenantId, departmentCode);

        var connections = (await uow.Repository<AiProviderConnection>().GetAllAsync(
            x => !x.IsDeleted && x.IsEnabled, ct)).ToList();

        foreach (var (sub, dept) in scopes)
        {
            var connection = connections.FirstOrDefault(c => c.SubTenantId == sub && c.DepartmentCode == dept);
            if (connection is null)
                continue;

            return Build(connection, protector);
        }

        return null;
    }

    private static ResolvedAiConfig Build(AiProviderConnection connection, IAiCredentialProtector protector)
    {
        var effectiveModel = FirstNonEmpty(
                connection.DefaultModel,
                AiProviderCatalog.Find(connection.ProviderCode)?.DefaultModel)
            ?? "gpt-4o-mini";

        return new ResolvedAiConfig
        {
            ProviderCode = connection.ProviderCode,
            Protocol = AiProviderCatalog.ResolveProtocol(connection.ProviderCode, effectiveModel),
            BaseUrl = AiProviderCatalog.ResolveBaseUrl(connection.ProviderCode, connection.BaseUrl)
                      ?? connection.BaseUrl
                      ?? string.Empty,
            ApiKey = string.IsNullOrWhiteSpace(connection.ApiKeyCipher) ? null : protector.Unprotect(connection.ApiKeyCipher),
            Model = effectiveModel,
            ConnectionId = connection.Id,
            ConnectionLabel = connection.Label,
        };
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}

public record GetAiProviderCatalogQuery : IRequest<BaseResult<List<AiProviderPresetDto>>>;

public record GetAiConnectionsQuery : IRequest<BaseResult<List<AiConnectionDto>>>
{
    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }
}

public record CreateAiConnectionCommand : IRequest<BaseResult<Guid>>
{
    public string Label { get; set; } = null!;
    public string ProviderCode { get; set; } = null!;
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? DefaultModel { get; set; }
    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }
}

public record UpdateAiConnectionCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
    public string Label { get; set; } = null!;
    public string ProviderCode { get; set; } = null!;
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? DefaultModel { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public record DeleteAiConnectionCommand : IRequest<BaseResult<bool>>
{
    public Guid Id { get; set; }
}

public record TestAiConnectionCommand : IRequest<BaseResult<AiConnectionTestResultDto>>
{
    public Guid Id { get; set; }
}

public record GetEffectiveAiConfigQuery : IRequest<BaseResult<EffectiveAiConfigDto>>
{
    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }
}

internal static class AgentFeatureHelpers
{
    internal static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    internal static async Task<Dictionary<Guid, string>> LoadSubTenantNamesAsync(IApplicationUnitOfWork uow, CancellationToken ct)
    {
        var subs = await uow.Repository<SubTenant>().GetAllAsync(x => !x.IsDeleted, ct);
        return subs.ToDictionary(x => x.Id, x => x.Name);
    }

    internal static string BuildScopeLabel(Guid? subTenantId, string? departmentCode, IReadOnlyDictionary<Guid, string> subNames)
    {
        var deptLabel = string.IsNullOrWhiteSpace(departmentCode) ? null : DepartmentEnums.GetLabel(departmentCode) ?? departmentCode;

        if (subTenantId is null)
            return deptLabel is null ? "Toàn công ty" : $"Toàn công ty · {deptLabel}";

        var subName = subNames.TryGetValue(subTenantId.Value, out var name) ? name : "Công ty con";
        return deptLabel is null ? $"{subName} · Toàn bộ" : $"{subName} · {deptLabel}";
    }

    internal static string? ValidateConnectionInput(string providerCode, string? baseUrl, string? apiKey, bool isCreate)
    {
        var preset = AiProviderCatalog.Find(providerCode);
        if (preset is null)
            return $"Provider \"{providerCode}\" không có trong danh mục hỗ trợ.";

        var effectiveBase = AgentFeatureHelpers.Clean(baseUrl) ?? preset.BaseUrl;
        if (string.IsNullOrWhiteSpace(effectiveBase))
            return "Provider này cần Base URL (vd: https://api.openai.com/v1).";
        if (!Uri.TryCreate(effectiveBase, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
            return "Base URL không hợp lệ (phải bắt đầu bằng http:// hoặc https://).";

        if (isCreate && !preset.KeyOptional && string.IsNullOrWhiteSpace(apiKey))
            return $"Nhập API key của {preset.DisplayName}.";

        return null;
    }
}

public class GetAiProviderCatalogHandler : IRequestHandler<GetAiProviderCatalogQuery, BaseResult<List<AiProviderPresetDto>>>
{
    public Task<BaseResult<List<AiProviderPresetDto>>> Handle(GetAiProviderCatalogQuery request, CancellationToken ct)
    {
        var items = AiProviderCatalog.All.Select(p => new AiProviderPresetDto
        {
            Code = p.Code,
            DisplayName = p.DisplayName,
            Protocol = p.Protocol,
            BaseUrl = p.BaseUrl,
            DocsUrl = p.DocsUrl,
            DefaultModel = p.DefaultModel,
            ApiKeyHint = p.ApiKeyHint,
            KeyOptional = p.KeyOptional,
            Note = p.Note,
            Models = p.Models.Select(m => new AiProviderModelDto { Id = m.Id, Label = m.Label }).ToList(),
        }).ToList();

        return Task.FromResult(BaseResult<List<AiProviderPresetDto>>.Ok(items));
    }
}

public class GetAiConnectionsHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetAiConnectionsQuery, BaseResult<List<AiConnectionDto>>>
{
    public async Task<BaseResult<List<AiConnectionDto>>> Handle(GetAiConnectionsQuery request, CancellationToken ct)
    {
        var scope = await AgentScopeResolver.ResolveAsync(userService, authenticatedUser);
        var subNames = await AgentFeatureHelpers.LoadSubTenantNamesAsync(uow, ct);

        var items = await uow.Repository<AiProviderConnection>().GetAllAsync(x => !x.IsDeleted, ct);

        var dtos = items
            .Where(x => scope.CanViewScope(x.SubTenantId, x.DepartmentCode))
            .Where(x => request.SubTenantId is null || x.SubTenantId == request.SubTenantId)
            .Where(x => string.IsNullOrWhiteSpace(request.DepartmentCode)
                        || string.Equals(x.DepartmentCode, DepartmentEnums.Normalize(request.DepartmentCode), StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.SubTenantId is null ? 0 : 1)
            .ThenBy(x => x.DepartmentCode ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(x => x.Created)
            .Select(x => ToDto(x, scope, subNames))
            .ToList();

        return BaseResult<List<AiConnectionDto>>.Ok(dtos);
    }

    internal static AiConnectionDto ToDto(
        AiProviderConnection x,
        AgentAccessScope scope,
        IReadOnlyDictionary<Guid, string> subNames)
    {
        var preset = AiProviderCatalog.Find(x.ProviderCode);
        var manageable = scope.CanManageScope(x.SubTenantId, x.DepartmentCode);

        return new AiConnectionDto
        {
            Id = x.Id,
            Label = x.Label,
            ProviderCode = x.ProviderCode,
            ProviderName = preset?.DisplayName ?? x.ProviderCode,
            SubTenantId = x.SubTenantId,
            DepartmentCode = x.DepartmentCode,
            ScopeLabel = AgentFeatureHelpers.BuildScopeLabel(x.SubTenantId, x.DepartmentCode, subNames),
            BaseUrl = AiProviderCatalog.ResolveBaseUrl(x.ProviderCode, x.BaseUrl) ?? x.BaseUrl ?? string.Empty,
            BaseUrlOverride = x.BaseUrl,
            DefaultModel = x.DefaultModel,
            ApiKeyHint = string.IsNullOrWhiteSpace(x.ApiKeyHint) ? null : $"••••{x.ApiKeyHint}",
            HasApiKey = !string.IsNullOrWhiteSpace(x.ApiKeyCipher),
            IsEnabled = x.IsEnabled,
            IsManageable = manageable,
            IsInherited = !manageable,
            LastTestedAtUtc = x.LastTestedAtUtc,
            LastTestStatus = x.LastTestStatus,
            LastTestMessage = x.LastTestMessage,
            CreatedAt = x.Created,
        };
    }
}

public class CreateAiConnectionHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAiCredentialProtector protector,
    IAuditLogService audit)
    : IRequestHandler<CreateAiConnectionCommand, BaseResult<Guid>>
{
    public async Task<BaseResult<Guid>> Handle(CreateAiConnectionCommand request, CancellationToken ct)
    {
        var scope = await AgentScopeResolver.ResolveAsync(userService, authenticatedUser);
        if (AgentScopeResolver.EnsureCanManage(scope) is { } deny)
            return BaseResult<Guid>.Failure(deny);

        var label = AgentFeatureHelpers.Clean(request.Label);
        if (string.IsNullOrWhiteSpace(label))
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, "Nhập tên gợi nhớ cho kết nối."));
        if (label.Length > 160)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, "Tên gợi nhớ tối đa 160 ký tự."));

        var (subTenantId, departmentCode, scopeError) = AgentScopeResolver.ResolveTargetScope(
            scope, request.SubTenantId, request.DepartmentCode);
        if (scopeError is not null)
            return BaseResult<Guid>.Failure(scopeError);

        var providerCode = request.ProviderCode?.Trim().ToLowerInvariant() ?? string.Empty;
        var preset = AiProviderCatalog.Find(providerCode);
        if (preset is null)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, $"Provider \"{request.ProviderCode}\" không có trong danh mục hỗ trợ."));

        var apiKey = AgentFeatureHelpers.Clean(request.ApiKey);
        if (AgentFeatureHelpers.ValidateConnectionInput(providerCode, request.BaseUrl, apiKey, isCreate: true) is { } inputError)
            return BaseResult<Guid>.Failure(new Error(ErrorCode.BadRequest, inputError));

        var entity = new AiProviderConnection
        {
            Id = Guid.NewGuid(),
            Label = label,
            ProviderCode = preset.Code,
            BaseUrl = AgentFeatureHelpers.Clean(request.BaseUrl),
            DefaultModel = AgentFeatureHelpers.Clean(request.DefaultModel) ?? preset.DefaultModel,
            ApiKeyCipher = apiKey is null ? null : protector.Protect(apiKey),
            ApiKeyHint = apiKey is null ? null : protector.Hint(apiKey),
            SubTenantId = subTenantId,
            DepartmentCode = departmentCode,
            IsEnabled = true,
        };

        await uow.Repository<AiProviderConnection>().AddAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "ai.connection.created",
            "ai_provider_connections",
            entity.Id.ToString(),
            "tenant",
            input: new Dictionary<string, object?>
            {
                ["label"] = entity.Label,
                ["providerCode"] = entity.ProviderCode,
                ["subTenantId"] = entity.SubTenantId?.ToString(),
                ["departmentCode"] = entity.DepartmentCode,
            });

        return BaseResult<Guid>.Ok(entity.Id);
    }
}

public class UpdateAiConnectionHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAiCredentialProtector protector,
    IAuditLogService audit)
    : IRequestHandler<UpdateAiConnectionCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateAiConnectionCommand request, CancellationToken ct)
    {
        var scope = await AgentScopeResolver.ResolveAsync(userService, authenticatedUser);
        if (AgentScopeResolver.EnsureCanManage(scope) is { } deny)
            return BaseResult<bool>.Failure(deny);

        var entity = await uow.Repository<AiProviderConnection>().GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy kết nối AI."));
        if (!scope.CanManageScope(entity.SubTenantId, entity.DepartmentCode))
            return BaseResult<bool>.Failure(new Error(ErrorCode.Forbidden, "Kết nối này ngoài phạm vi quản lý của bạn."));

        var label = AgentFeatureHelpers.Clean(request.Label);
        if (string.IsNullOrWhiteSpace(label))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Nhập tên gợi nhớ cho kết nối."));

        var providerCode = request.ProviderCode?.Trim().ToLowerInvariant() ?? entity.ProviderCode;
        var preset = AiProviderCatalog.Find(providerCode);
        if (preset is null && !string.Equals(providerCode, entity.ProviderCode, StringComparison.OrdinalIgnoreCase))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, $"Provider \"{request.ProviderCode}\" không có trong danh mục hỗ trợ."));

        string? newCipher = entity.ApiKeyCipher;
        string? newHint = entity.ApiKeyHint;
        if (request.ApiKey is not null)
        {
            var apiKey = AgentFeatureHelpers.Clean(request.ApiKey);
            if (apiKey is null)
            {
                newCipher = null;
                newHint = null;
            }
            else
            {
                newCipher = protector.Protect(apiKey);
                newHint = protector.Hint(apiKey);
            }
        }

        if (string.IsNullOrWhiteSpace(newCipher) && !(preset?.KeyOptional ?? false))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, $"Nhập API key của {preset?.DisplayName ?? providerCode}."));

        if (AgentFeatureHelpers.ValidateConnectionInput(providerCode, request.BaseUrl, newCipher is null ? null : "present", isCreate: true) is { } inputError
            && !inputError.StartsWith("Nhập API key", StringComparison.Ordinal))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, inputError));

        entity.Label = label;
        entity.ProviderCode = providerCode;
        entity.BaseUrl = AgentFeatureHelpers.Clean(request.BaseUrl);
        entity.DefaultModel = AgentFeatureHelpers.Clean(request.DefaultModel);
        entity.ApiKeyCipher = newCipher;
        entity.ApiKeyHint = newHint;
        entity.IsEnabled = request.IsEnabled;

        await uow.Repository<AiProviderConnection>().UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "ai.connection.updated",
            "ai_provider_connections",
            entity.Id.ToString(),
            "tenant",
            input: new Dictionary<string, object?>
            {
                ["label"] = entity.Label,
                ["providerCode"] = entity.ProviderCode,
                ["isEnabled"] = entity.IsEnabled,
                ["apiKeyChanged"] = request.ApiKey is not null,
            });

        return BaseResult<bool>.Ok(true);
    }
}

public class DeleteAiConnectionHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAuditLogService audit)
    : IRequestHandler<DeleteAiConnectionCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteAiConnectionCommand request, CancellationToken ct)
    {
        var scope = await AgentScopeResolver.ResolveAsync(userService, authenticatedUser);
        if (AgentScopeResolver.EnsureCanManage(scope) is { } deny)
            return BaseResult<bool>.Failure(deny);

        var repo = uow.Repository<AiProviderConnection>();
        var entity = await repo.GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy kết nối AI."));
        if (!scope.CanManageScope(entity.SubTenantId, entity.DepartmentCode))
            return BaseResult<bool>.Failure(new Error(ErrorCode.Forbidden, "Kết nối này ngoài phạm vi quản lý của bạn."));

        var teamsUsing = (await uow.Repository<AgentTeam>().GetAllAsync(
            x => !x.IsDeleted && x.ProviderConnectionId == entity.Id, ct)).Count();
        var agentsUsing = (await uow.Repository<Agent>().GetAllAsync(
            x => !x.IsDeleted && x.ProviderConnectionId == entity.Id, ct)).Count();
        if (teamsUsing + agentsUsing > 0)
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest,
                $"Kết nối đang được {teamsUsing} đội agent và {agentsUsing} agent sử dụng. Gỡ khỏi đội/agent trước khi xoá."));

        await repo.SoftDeleteAsync(entity, "tenant", ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync("ai.connection.deleted", "ai_provider_connections", entity.Id.ToString(), "tenant");
        return BaseResult<bool>.Ok(true);
    }
}

public class TestAiConnectionHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAiCredentialProtector protector,
    IAiChatCompletionService ai,
    IAuditLogService audit)
    : IRequestHandler<TestAiConnectionCommand, BaseResult<AiConnectionTestResultDto>>
{
    public async Task<BaseResult<AiConnectionTestResultDto>> Handle(TestAiConnectionCommand request, CancellationToken ct)
    {
        var scope = await AgentScopeResolver.ResolveAsync(userService, authenticatedUser);
        if (AgentScopeResolver.EnsureCanManage(scope) is { } deny)
            return BaseResult<AiConnectionTestResultDto>.Failure(deny);

        var entity = await uow.Repository<AiProviderConnection>().GetByIdAsync(request.Id, ct);
        if (entity is null || entity.IsDeleted)
            return BaseResult<AiConnectionTestResultDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy kết nối AI."));
        if (!scope.CanManageScope(entity.SubTenantId, entity.DepartmentCode))
            return BaseResult<AiConnectionTestResultDto>.Failure(new Error(ErrorCode.Forbidden, "Kết nối này ngoài phạm vi quản lý của bạn."));

        var preset = AiProviderCatalog.Find(entity.ProviderCode);
        var model = entity.DefaultModel
                    ?? preset?.DefaultModel
                    ?? (preset?.Models.FirstOrDefault()?.Id);
        if (string.IsNullOrWhiteSpace(model))
            return BaseResult<AiConnectionTestResultDto>.Failure(new Error(ErrorCode.BadRequest, "Kết nối chưa có model để kiểm tra."));

        var apiKey = string.IsNullOrWhiteSpace(entity.ApiKeyCipher) ? null : protector.Unprotect(entity.ApiKeyCipher);
        if (!string.IsNullOrWhiteSpace(entity.ApiKeyCipher) && apiKey is null)
            return BaseResult<AiConnectionTestResultDto>.Failure(new Error(ErrorCode.BadRequest,
                "Không giải mã được API key đã lưu (khoá mã hoá thay đổi). Nhập lại API key rồi thử lại."));

        var options = new AiChatProviderOptions
        {
            ProviderCode = entity.ProviderCode,
            Protocol = AiProviderCatalog.ResolveProtocol(entity.ProviderCode, model),
            BaseUrl = AiProviderCatalog.ResolveBaseUrl(entity.ProviderCode, entity.BaseUrl) ?? string.Empty,
            ApiKey = apiKey,
            Model = model,
        };

        var result = await ai.TestAsync(options, ct);

        entity.LastTestedAtUtc = DateTimeOffset.UtcNow;
        entity.LastTestStatus = result.Success ? "success" : "failed";
        entity.LastTestMessage = result.Message;
        await uow.Repository<AiProviderConnection>().UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "ai.connection.tested",
            "ai_provider_connections",
            entity.Id.ToString(),
            "tenant",
            input: new Dictionary<string, object?> { ["model"] = model },
            output: new Dictionary<string, object?>
            {
                ["success"] = result.Success,
                ["latencyMs"] = result.LatencyMs,
                ["message"] = result.Message,
            });

        return BaseResult<AiConnectionTestResultDto>.Ok(new AiConnectionTestResultDto
        {
            Success = result.Success,
            LatencyMs = result.LatencyMs,
            Model = result.Model ?? model,
            Message = result.Message,
        });
    }
}

public class GetEffectiveAiConfigHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAiCredentialProtector protector,
    IAiChatCompletionService ai)
    : IRequestHandler<GetEffectiveAiConfigQuery, BaseResult<EffectiveAiConfigDto>>
{
    public async Task<BaseResult<EffectiveAiConfigDto>> Handle(GetEffectiveAiConfigQuery request, CancellationToken ct)
    {
        var scopeResult = await AiChat.AiChatScopeResolver.ResolveAsync(
            userService, authenticatedUser, request.SubTenantId, request.DepartmentCode);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<EffectiveAiConfigDto>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));

        var scope = scopeResult.Data;
        var resolved = await AiConfigResolver.ResolveAsync(uow, protector, scope.SubTenantId, scope.DepartmentCode, ct);

        if (resolved is not null)
        {
            return BaseResult<EffectiveAiConfigDto>.Ok(new EffectiveAiConfigDto
            {
                IsConfigured = true,
                Source = "connection",
                SourceLabel = $"Kết nối AI \"{resolved.ConnectionLabel}\"",
                ProviderCode = resolved.ProviderCode,
                ProviderName = AiProviderCatalog.DisplayName(resolved.ProviderCode),
                Protocol = resolved.Protocol,
                Model = resolved.Model,
                ConnectionId = resolved.ConnectionId,
                ConnectionLabel = resolved.ConnectionLabel,
                SubTenantId = scope.SubTenantId,
                DepartmentCode = scope.DepartmentCode,
                DepartmentLabel = string.IsNullOrWhiteSpace(scope.DepartmentCode)
                    ? null
                    : DepartmentEnums.GetLabel(scope.DepartmentCode) ?? scope.DepartmentCode,
            });
        }

        var env = ai.EnvironmentInfo;
        return BaseResult<EffectiveAiConfigDto>.Ok(new EffectiveAiConfigDto
        {
            IsConfigured = env.Configured,
            Source = env.Configured ? "env" : "stub",
            SourceLabel = env.Configured
                ? "Cấu hình hệ thống (AiSettings)"
                : "Chế độ demo — trả lời từ dữ liệu snapshot (chưa cấu hình kết nối AI)",
            ProviderCode = env.ProviderCode,
            ProviderName = env.ProviderCode is null ? null : AiProviderCatalog.DisplayName(env.ProviderCode),
            Model = env.Model,
            SubTenantId = scope.SubTenantId,
            DepartmentCode = scope.DepartmentCode,
            DepartmentLabel = string.IsNullOrWhiteSpace(scope.DepartmentCode)
                ? null
                : DepartmentEnums.GetLabel(scope.DepartmentCode) ?? scope.DepartmentCode,
        });
    }
}
