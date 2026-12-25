using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Features.DataStudio.Metrics;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Mcp;

public sealed record McpMeDto
{
    public Guid? UserId { get; init; }
    public string Email { get; init; } = "";
    public string FullName { get; init; } = "";
    public string? TenantCode { get; init; }
    public Guid? SubTenantId { get; init; }
    public bool IsTenantAdmin { get; init; }
    public List<string> Roles { get; init; } = [];
    public List<string> Departments { get; init; } = [];
}

public sealed record McpCatalogModelDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public long? RowCount { get; init; }
    public DateTimeOffset? LastRefreshedAt { get; init; }
}

public sealed record McpCatalogDto
{
    public List<McpCatalogModelDto> Models { get; init; } = [];
    public List<MetricDto> Metrics { get; init; } = [];
}

public sealed record McpModelDescriptionDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public List<DataModelFieldDto> Fields { get; init; } = [];
    public List<MetricDto> Metrics { get; init; } = [];
}

public sealed record GetMcpMeQuery : IRequest<BaseResult<McpMeDto>>;

public sealed record GetMcpCatalogQuery(string? Search) : IRequest<BaseResult<McpCatalogDto>>;

public sealed record GetMcpModelQuery(Guid ModelId) : IRequest<BaseResult<McpModelDescriptionDto>>;

public sealed record McpQueryCommand : IRequest<BaseResult<TabularResult>>
{
    public Guid ModelId { get; init; }
    public QuerySpec Spec { get; init; } = new();
}

public static class McpRules
{
    public const int DefaultLimit = 200;
    public const int MaxLimit = 1000;
    public const int CatalogMaxModels = 30;

    public static Error ModelNotFound() => new(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu hoặc mô hình chưa được xuất bản.");

    public static IQueryable<DataModel> VisibleModels(IQueryable<DataModel> models, ViewerScope scope)
    {
        models = models.Where(x => !x.IsDeleted && x.Status == ModelStatuses.Published && x.PublishedVersion != null);
        return scope.IsTenantAdmin
            ? models
            : models.Where(x => x.SubTenantId == null || x.SubTenantId == scope.SubTenantId);
    }

    public static ViewerDataScope DataScopeOf(ViewerScope scope) => scope.IsTenantAdmin
        ? new ViewerDataScope { HidePii = true, IsAdmin = false }
        : new ViewerDataScope
        {
            SubTenantId = scope.SubTenantId?.ToString(),
            DepartmentCodes = scope.DepartmentCodes,
            HidePii = true,
            IsAdmin = false,
        };

    public static QuerySpec Clamp(QuerySpec spec)
    {
        var limit = spec.Limit is > 0 ? Math.Min(spec.Limit.Value, MaxLimit) : DefaultLimit;
        return spec with { Limit = limit, Offset = spec.Offset is > 0 ? spec.Offset : null };
    }
}

public sealed class GetMcpMeHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow, ITenantContext tenantContext) : IRequestHandler<GetMcpMeQuery, BaseResult<McpMeDto>>
{
    public async Task<BaseResult<McpMeDto>> Handle(GetMcpMeQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return BaseResult<McpMeDto>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var me = await userService.GetCurrentUserAsync();
        return BaseResult<McpMeDto>.Ok(new McpMeDto
        {
            UserId = scope.UserId,
            Email = me.Data?.Email ?? "",
            FullName = me.Data?.FullName ?? "",
            TenantCode = tenantContext.TenantCode,
            SubTenantId = scope.SubTenantId,
            IsTenantAdmin = scope.IsTenantAdmin,
            Roles = scope.SystemRoles.ToList(),
            Departments = scope.DepartmentCodes.ToList(),
        });
    }
}

public sealed class GetMcpCatalogHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow) : IRequestHandler<GetMcpCatalogQuery, BaseResult<McpCatalogDto>>
{
    public async Task<BaseResult<McpCatalogDto>> Handle(GetMcpCatalogQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return BaseResult<McpCatalogDto>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var term = request.Search?.Trim();
        var allMetrics = await uow.Repository<Metric>().GetQueryable(x => !x.IsDeleted && x.Status == "active")
            .OrderBy(x => x.Code).Take(500).ToListAsync(ct);

        var matchedMetrics = string.IsNullOrEmpty(term)
            ? allMetrics
            : allMetrics.Where(m => m.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || m.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (m.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        var metricModelIds = matchedMetrics.Where(m => m.ModelId != null).Select(m => m.ModelId!.Value).Distinct().ToList();

        var models = McpRules.VisibleModels(uow.Repository<DataModel>().GetQueryable(x => true), scope);
        if (!string.IsNullOrEmpty(term))
        {
            var lower = term.ToLower();
            models = models.Where(x => x.Name.ToLower().Contains(lower) || x.Code.ToLower().Contains(lower)
                || (x.Description != null && x.Description.ToLower().Contains(lower)) || metricModelIds.Contains(x.Id));
        }

        var items = await models.OrderBy(x => x.Name).Take(McpRules.CatalogMaxModels)
            .Select(x => new McpCatalogModelDto
            {
                Id = x.Id, Code = x.Code, Name = x.Name, Description = x.Description,
                RowCount = x.RowCount, LastRefreshedAt = x.LastRefreshedAt,
            })
            .ToListAsync(ct);

        var visibleIds = items.Select(m => m.Id).ToHashSet();
        var metrics = matchedMetrics.Where(m => m.ModelId is null || visibleIds.Contains(m.ModelId.Value)).ToList();

        return BaseResult<McpCatalogDto>.Ok(new McpCatalogDto { Models = items, Metrics = metrics.Select(MetricRules.ToDto).ToList() });
    }
}

public sealed class GetMcpModelHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow, ITenantContext tenantContext) : IRequestHandler<GetMcpModelQuery, BaseResult<McpModelDescriptionDto>>
{
    public async Task<BaseResult<McpModelDescriptionDto>> Handle(GetMcpModelQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return BaseResult<McpModelDescriptionDto>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var model = await McpRules.VisibleModels(uow.Repository<DataModel>().GetQueryable(x => true), scope)
            .FirstOrDefaultAsync(x => x.Id == request.ModelId, ct);
        if (model is null)
            return BaseResult<McpModelDescriptionDto>.Failure(McpRules.ModelNotFound());

        var detail = await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct);
        var metrics = await uow.Repository<Metric>()
            .GetQueryable(x => !x.IsDeleted && x.Status == "active" && (x.ModelId == model.Id || x.ModelId == null))
            .OrderBy(x => x.Code).ToListAsync(ct);

        return BaseResult<McpModelDescriptionDto>.Ok(new McpModelDescriptionDto
        {
            Id = model.Id,
            Code = model.Code,
            Name = model.Name,
            Description = model.Description,
            Fields = detail.PublishedFields.Where(f => !f.IsHidden).ToList(),
            Metrics = metrics.Select(MetricRules.ToDto).ToList(),
        });
    }
}

public sealed class McpQueryHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow, IModelQueryService queryService) : IRequestHandler<McpQueryCommand, BaseResult<TabularResult>>
{
    public async Task<BaseResult<TabularResult>> Handle(McpQueryCommand request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var visible = await McpRules.VisibleModels(uow.Repository<DataModel>().GetQueryable(x => true), scope)
            .AnyAsync(x => x.Id == request.ModelId, ct);
        if (!visible)
            return BaseResult<TabularResult>.Failure(McpRules.ModelNotFound());

        var data = McpRules.DataScopeOf(scope);
        return await queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = request.ModelId,
            UseDraft = false,
            Spec = McpRules.Clamp(request.Spec),
            SubTenantId = data.SubTenantId,
            DepartmentCodes = data.DepartmentCodes,
            IsAdmin = data.IsAdmin,
            HidePii = data.HidePii,
        }, ct);
    }
}
