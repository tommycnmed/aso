using AppCore.Application.Features.DataStudio.Expressions;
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
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Models;

public record DataModelListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string Status { get; init; } = null!;
    public int? PublishedVersion { get; init; }
    public string StorageMode { get; init; } = null!;
    public string? RefreshPolicyJson { get; init; }
    public DateTimeOffset? LastRefreshedAt { get; init; }
    public long? RowCount { get; init; }
    public bool IsSystem { get; init; }
    public DateTimeOffset Created { get; init; }
    public DateTimeOffset? LastModified { get; init; }
    public int DependentCount { get; init; }
}

public sealed record DataModelDetailDto : DataModelListItemDto
{
    public DataModelDefinition Definition { get; init; } = new();
    public List<DataModelFieldDto> PublishedFields { get; init; } = [];
    public bool HasUnpublishedChanges { get; init; }
    public List<string> Issues { get; init; } = [];
}

public sealed record DataModelFieldDto
{
    public string Key { get; init; } = null!;
    public string Label { get; init; } = null!;
    public string DataType { get; init; } = null!;
    public string? DisplayType { get; init; }
    public string Role { get; init; } = null!;
    public string? DefaultAgg { get; init; }
    public string? Format { get; init; }
    public string? SemanticTag { get; init; }
    public bool IsHidden { get; init; }
}

public sealed record ColumnStatDto
{
    public string Key { get; init; } = null!;
    public decimal NullRatio { get; init; }
    public object? Min { get; init; }
    public object? Max { get; init; }
    public long? Distinct { get; init; }
}

public sealed record ModelPreviewDto
{
    public TabularResult Data { get; init; } = new();
    public long TotalRows { get; init; }
    public List<ColumnStatDto> ColumnStats { get; init; } = [];
    public List<string> Warnings { get; init; } = [];
}

public sealed record ModelChangeDto(string Key, string Kind, string Detail);

public sealed record ModelDependentDto(string SourceType, Guid SourceId, List<string> Fields, string Severity);

public sealed record ModelImpactDto
{
    public bool IsPublished { get; init; }
    public List<ModelChangeDto> Changes { get; init; } = [];
    public List<ModelDependentDto> Dependents { get; init; } = [];
    public List<string> Issues { get; init; } = [];
    public bool CanPublish { get; init; }
}

public sealed record GetDataModelsQuery : IRequest<PagedResponse<DataModelListItemDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? Search { get; init; }
    public string? Status { get; init; }
}

public sealed record GetDataModelQuery(Guid Id) : IRequest<BaseResult<DataModelDetailDto>>;

public sealed record CreateDataModelCommand : IRequest<BaseResult<DataModelDetailDto>>
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public DataModelDefinition? Definition { get; init; }
}

public sealed record UpdateDataModelDraftCommand : IRequest<BaseResult<DataModelDetailDto>>
{
    public Guid Id { get; set; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public DataModelDefinition Definition { get; init; } = new();
}

public sealed record DeleteDataModelCommand(Guid Id) : IRequest<BaseResult>;

public sealed record PreviewDataModelQuery(Guid Id, int Limit = 100) : IRequest<BaseResult<ModelPreviewDto>>;

public sealed record GetDataModelImpactQuery(Guid Id) : IRequest<BaseResult<ModelImpactDto>>;

public sealed record PublishDataModelCommand : IRequest<BaseResult<DataModelDetailDto>>
{
    public Guid Id { get; set; }
    public string? ChangeNote { get; init; }
}

public sealed class GetDataModelsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDataModelsQuery, PagedResponse<DataModelListItemDto>>
{
    public async Task<PagedResponse<DataModelListItemDto>> Handle(GetDataModelsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<DataModel>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);

        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var total = await query.CountAsync(ct);
        var models = await query.OrderBy(x => x.Name)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        var ids = models.Select(m => m.Id).ToList();
        var dependents = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Model && ids.Contains(x.TargetId) && !x.IsDeleted)
            .GroupBy(x => x.TargetId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return PagedResponse<DataModelListItemDto>.Ok(new DTOs.PaginationResponseDto<DataModelListItemDto>(
            models.Select(m => DataModelMapper.ToListItem(m, dependents.GetValueOrDefault(m.Id))).ToList(),
            total, pageNumber, pageSize));
    }
}

public sealed class GetDataModelHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<GetDataModelQuery, BaseResult<DataModelDetailDto>>
{
    public async Task<BaseResult<DataModelDetailDto>> Handle(GetDataModelQuery request, CancellationToken ct)
    {
        var model = await uow.Repository<DataModel>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        return BaseResult<DataModelDetailDto>.Ok(await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct));
    }
}

public sealed partial class CreateDataModelHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<CreateDataModelCommand, BaseResult<DataModelDetailDto>>
{
    public async Task<BaseResult<DataModelDetailDto>> Handle(CreateDataModelCommand request, CancellationToken ct)
    {
        var code = request.Code?.Trim() ?? "";
        if (!CodePattern().IsMatch(code))
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid,
                "Mã model chỉ gồm chữ thường, số, gạch dưới và bắt đầu bằng chữ.", "code"));
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tên model bắt buộc, tối đa 200 ký tự.", "name"));

        var repo = uow.Repository<DataModel>();
        if (await repo.GetQueryable(x => x.Code == code && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã model '{code}' đã tồn tại.", "code"));

        var model = new DataModel
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description,
            Status = ModelStatuses.Draft,
            StorageMode = StorageModes.Virtual,
            DraftDefinitionJson = (request.Definition ?? new DataModelDefinition()).ToJson(),
        };
        await repo.AddAsync(model, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DataModelDetailDto>.Ok(await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct));
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,99}$")]
    private static partial Regex CodePattern();
}

public sealed class UpdateDataModelDraftHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<UpdateDataModelDraftCommand, BaseResult<DataModelDetailDto>>
{
    public async Task<BaseResult<DataModelDetailDto>> Handle(UpdateDataModelDraftCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DataModel>();
        var model = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.IsSystem)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.Forbidden, "Model hệ thống chỉ đọc."));

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
                return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tên model bắt buộc, tối đa 200 ký tự.", "name"));
            model.Name = request.Name.Trim();
        }
        if (request.Description is not null)
            model.Description = request.Description;
        model.DraftDefinitionJson = request.Definition.ToJson();

        await repo.UpdateAsync(model, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DataModelDetailDto>.Ok(await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct));
    }
}

public sealed class DeleteDataModelHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<DeleteDataModelCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteDataModelCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DataModel>();
        var model = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.IsSystem)
            return BaseResult.Failure(new Error(ErrorCode.Forbidden, "Không xoá được model hệ thống."));

        var dependents = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Model && x.TargetId == model.Id && !x.IsDeleted)
            .Select(x => x.SourceType + ":" + x.SourceId)
            .ToListAsync(ct);
        if (dependents.Count > 0)
            return BaseResult.Failure(new Error(ErrorCode.BadRequest,
                $"Model đang được dùng bởi {dependents.Count} đối tượng ({string.Join(", ", dependents.Take(10))}). Gỡ các phụ thuộc trước khi xoá."));

        await repo.SoftDeleteAsync(model, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class PreviewDataModelHandler(
    IApplicationUnitOfWork uow,
    IModelQueryService queryService,
    IModelQueryExecutor executor,
    ITenantContext tenantContext)
    : IRequestHandler<PreviewDataModelQuery, BaseResult<ModelPreviewDto>>
{
    public async Task<BaseResult<ModelPreviewDto>> Handle(PreviewDataModelQuery request, CancellationToken ct)
    {
        var model = await uow.Repository<DataModel>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<ModelPreviewDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));

        var definition = DataModelDefinition.Parse(model.DraftDefinitionJson);
        var input = await ModelInputLoader.LoadAsync(uow, model.Id, definition, null, ct);
        var ctx = ModelQueryService.CreateContext(tenantContext.TenantId!);

        ModelBase meta;
        var bag = new SqlParameterBag();
        try
        {
            meta = ModelBaseBuilder.Build(input, ctx, bag, includePrimaryId: true);
        }
        catch (QueryCompileException ex)
        {
            return BaseResult<ModelPreviewDto>.Failure(new Error(ex.Code, ex.Message));
        }

        var spec = new QuerySpec
        {
            Mode = QueryModes.Rows,
            Dimensions = meta.Ordered.Select(c => new QueryDimension { Field = c.Key }).ToList(),
            Limit = Math.Clamp(request.Limit, 1, 500),
        };
        var data = await queryService.ExecuteAsync(new ModelQueryRequest { ModelId = model.Id, UseDraft = true, IsAdmin = true, Spec = spec }, ct);
        if (!data.Success)
            return BaseResult<ModelPreviewDto>.Failure(data.Errors);

        var pid = $"b.{SqlText.Identifier(ModelBaseBuilder.PrimaryIdColumn)}";
        var select = new List<string> { "COUNT(*)", $"COUNT(DISTINCT {pid})" };
        foreach (var c in meta.Ordered)
        {
            var comparable = c.Type is ExprType.Number or ExprType.Date or ExprType.DateTime;
            select.Add($"COUNT({c.Sql})");
            select.Add(comparable ? $"MIN({c.Sql})" : "NULL");
            select.Add(comparable ? $"MAX({c.Sql})" : "NULL");
            select.Add(c.Type == ExprType.Json ? "NULL" : $"COUNT(DISTINCT {c.Sql})");
        }

        List<object?[]> statRows;
        try
        {
            statRows = await executor.ExecuteStatementAsync(
                new CompiledStatement($"WITH b AS ({meta.Sql}) SELECT {string.Join(", ", select)} FROM b", bag.Items.ToList()),
                TimeSpan.FromSeconds(30), ct);
        }
        catch (ModelQueryTimeoutException)
        {
            return BaseResult<ModelPreviewDto>.Ok(new ModelPreviewDto
            {
                Data = data.Data,
                TotalRows = data.Data.Total ?? 0,
                Warnings = ["Không tính được thống kê trong 30 giây — dữ liệu lớn, nên chuyển model sang chế độ materialized."],
            });
        }

        var row = statRows[0];
        var totalRows = Convert.ToInt64(row[0]);
        var primaryRows = Convert.ToInt64(row[1]);
        var stats = new List<ColumnStatDto>();
        for (var i = 0; i < meta.Ordered.Count; i++)
        {
            var nonNull = Convert.ToInt64(row[2 + i * 4]);
            stats.Add(new ColumnStatDto
            {
                Key = meta.Ordered[i].Key,
                NullRatio = totalRows == 0 ? 0 : Math.Round((totalRows - nonNull) * 100m / totalRows, 2),
                Min = row[3 + i * 4],
                Max = row[4 + i * 4],
                Distinct = row[5 + i * 4] is null ? null : Convert.ToInt64(row[5 + i * 4]),
            });
        }

        var warnings = new List<string>();
        if (primaryRows > 0 && totalRows > primaryRows)
            warnings.Add($"Phép nối làm tăng số dòng {Math.Round((totalRows - primaryRows) * 100m / primaryRows, 1)}% " +
                         $"({primaryRows:N0} → {totalRows:N0}) — tổng các chỉ số có thể bị nhân lên. Kiểm tra điều kiện nối.");

        var sourceIds = definition.Sources
            .Where(s => string.IsNullOrWhiteSpace(s.Kind) || s.Kind == ModelSourceKinds.Dataset)
            .Select(s => s.DatasetId)
            .ToList();
        var lowQuality = await uow.Repository<DatasetField>()
            .GetQueryable(x => sourceIds.Contains(x.DatasetId) && !x.IsDeleted
                               && x.ValidRatio != null && x.ValidRatio < 95)
            .Select(x => new { x.Key, x.ValidRatio })
            .ToListAsync(ct);
        warnings.AddRange(lowQuality.Select(f =>
            $"Trường '{f.Key}' chỉ ép kiểu được {f.ValidRatio}% giá trị — giá trị lỗi sẽ thành rỗng."));

        return BaseResult<ModelPreviewDto>.Ok(new ModelPreviewDto
        {
            Data = data.Data,
            TotalRows = totalRows,
            ColumnStats = stats,
            Warnings = warnings,
        });
    }
}

public sealed class GetDataModelImpactHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<GetDataModelImpactQuery, BaseResult<ModelImpactDto>>
{
    public async Task<BaseResult<ModelImpactDto>> Handle(GetDataModelImpactQuery request, CancellationToken ct)
    {
        var model = await uow.Repository<DataModel>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<ModelImpactDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        return BaseResult<ModelImpactDto>.Ok(await DataModelImpact.AnalyzeAsync(uow, tenantContext, model, ct));
    }
}

public sealed class PublishDataModelHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext,
    IAuthenticatedUserService user,
    IModelQueryService queryService)
    : IRequestHandler<PublishDataModelCommand, BaseResult<DataModelDetailDto>>
{
    public async Task<BaseResult<DataModelDetailDto>> Handle(PublishDataModelCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DataModel>();
        var model = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.IsSystem)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.Forbidden, "Model hệ thống chỉ đọc."));

        var impact = await DataModelImpact.AnalyzeAsync(uow, tenantContext, model, ct);
        if (impact.Issues.Count > 0)
            return BaseResult<DataModelDetailDto>.Failure(impact.Issues.Select(i => new Error(ErrorCode.InvalidModelDefinition, i)).ToList());
        if (!impact.CanPublish)
            return BaseResult<DataModelDetailDto>.Failure(new Error(ErrorCode.BadRequest,
                "Không thể xuất bản: thay đổi làm hỏng " +
                string.Join(", ", impact.Dependents.Where(d => d.Severity == "blocking").Select(d => $"{d.SourceType} {d.SourceId} ({string.Join(", ", d.Fields)})"))));

        var definition = DataModelDefinition.Parse(model.DraftDefinitionJson);
        var input = await ModelInputLoader.LoadAsync(uow, model.Id, definition, null, ct);
        var meta = ModelBaseBuilder.Build(input, ModelQueryService.CreateContext(tenantContext.TenantId!), new SqlParameterBag());

        var version = (model.PublishedVersion ?? 0) + 1;
        await uow.Repository<DataModelVersion>().AddAsync(new DataModelVersion
        {
            Id = Guid.NewGuid(),
            ModelId = model.Id,
            Version = version,
            DefinitionJson = definition.ToJson(),
            CompiledSql = meta.Sql,
            PublishedAt = DateTimeOffset.UtcNow,
            PublishedBy = Guid.TryParse(user.UserId, out var userId) ? userId : null,
            ChangeNote = request.ChangeNote,
        }, ct);

        await uow.Repository<DataModelField>().AddRangeAsync(meta.Ordered.Select((c, i) => new DataModelField
        {
            Id = Guid.NewGuid(),
            ModelId = model.Id,
            Version = version,
            Key = c.Key,
            Label = c.Label,
            DataType = c.DataType,
            DisplayType = c.DisplayType,
            Role = c.Role,
            DefaultAgg = c.DefaultAgg,
            Format = c.Format,
            SemanticTag = c.SemanticTag,
            IsHidden = c.Hidden,
            IsPii = c.IsPii,
            SortOrder = i,
        }).ToList(), ct);

        var depRepo = uow.Repository<DataDependency>();
        var oldDeps = await depRepo.GetQueryable(x => x.SourceType == DependencyTypes.Model && x.SourceId == model.Id && !x.IsDeleted,
            disableTracking: false).ToListAsync(ct);
        if (oldDeps.Count > 0)
            await depRepo.DeleteRangeAsync(oldDeps, ct);
        await depRepo.AddRangeAsync(definition.Sources
            .Where(s => string.IsNullOrWhiteSpace(s.Kind) || s.Kind == ModelSourceKinds.Dataset)
            .Select(s => s.DatasetId).Distinct().Select(datasetId => new DataDependency
        {
            Id = Guid.NewGuid(),
            SourceType = DependencyTypes.Model,
            SourceId = model.Id,
            TargetType = DependencyTypes.Dataset,
            TargetId = datasetId,
        }).ToList(), ct);

        model.PublishedVersion = version;
        model.Status = ModelStatuses.Published;
        model.PhysicalTable = null;
        await repo.UpdateAsync(model, ct);
        await uow.SaveChangesAsync();
        await queryService.InvalidateAsync(model.Id);

        return BaseResult<DataModelDetailDto>.Ok(await DataModelMapper.ToDetailAsync(uow, tenantContext, model, ct));
    }
}

public static class DependencyTypes
{
    public const string Model = "model";
    public const string Dataset = "dataset";
    public const string Widget = "widget";
    public const string Dashboard = "dashboard";
    public const string Metric = "metric";
    public const string Form = "form";
}

internal static class DataModelMapper
{
    public static DataModelListItemDto ToListItem(DataModel m, int dependentCount) => new()
    {
        Id = m.Id,
        Code = m.Code,
        Name = m.Name,
        Description = m.Description,
        Status = m.Status,
        PublishedVersion = m.PublishedVersion,
        StorageMode = m.StorageMode,
        RefreshPolicyJson = m.RefreshPolicyJson,
        LastRefreshedAt = m.LastRefreshedAt,
        RowCount = m.RowCount,
        IsSystem = m.IsSystem,
        Created = m.Created,
        LastModified = m.LastModified,
        DependentCount = dependentCount,
    };

    public static async Task<DataModelDetailDto> ToDetailAsync(IApplicationUnitOfWork uow, ITenantContext tenantContext,
        DataModel m, CancellationToken ct)
    {
        var draft = DataModelDefinition.Parse(m.DraftDefinitionJson);
        var fields = new List<DataModelFieldDto>();
        var hasChanges = true;
        if (m.PublishedVersion is { } version)
        {
            fields = await uow.Repository<DataModelField>()
                .GetQueryable(x => x.ModelId == m.Id && x.Version == version)
                .OrderBy(x => x.SortOrder)
                .Select(x => new DataModelFieldDto
                {
                    Key = x.Key,
                    Label = x.Label,
                    DataType = x.DataType,
                    DisplayType = x.DisplayType,
                    Role = x.Role,
                    DefaultAgg = x.DefaultAgg,
                    Format = x.Format,
                    SemanticTag = x.SemanticTag,
                    IsHidden = x.IsHidden,
                })
                .ToListAsync(ct);
            var publishedJson = await uow.Repository<DataModelVersion>()
                .GetQueryable(x => x.ModelId == m.Id && x.Version == version)
                .Select(x => x.DefinitionJson)
                .FirstOrDefaultAsync(ct);
            hasChanges = publishedJson is null || DataModelDefinition.Parse(publishedJson).ToJson() != draft.ToJson();
        }

        var dependents = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Model && x.TargetId == m.Id && !x.IsDeleted)
            .CountAsync(ct);

        return new DataModelDetailDto
        {
            Id = m.Id,
            Code = m.Code,
            Name = m.Name,
            Description = m.Description,
            Status = m.Status,
            PublishedVersion = m.PublishedVersion,
            StorageMode = m.StorageMode,
            RefreshPolicyJson = m.RefreshPolicyJson,
            LastRefreshedAt = m.LastRefreshedAt,
            RowCount = m.RowCount,
            IsSystem = m.IsSystem,
            Created = m.Created,
            LastModified = m.LastModified,
            DependentCount = dependents,
            Definition = draft,
            PublishedFields = fields,
            HasUnpublishedChanges = hasChanges,
            Issues = await ValidateDraftAsync(uow, tenantContext, m.Id, draft, ct),
        };
    }

    public static async Task<List<string>> ValidateDraftAsync(IApplicationUnitOfWork uow, ITenantContext tenantContext,
        Guid modelId, DataModelDefinition draft, CancellationToken ct)
    {
        try
        {
            var input = await ModelInputLoader.LoadAsync(uow, modelId, draft, null, ct);
            ModelBaseBuilder.Build(input, ModelQueryService.CreateContext(tenantContext.TenantId!), new SqlParameterBag());
            return [];
        }
        catch (QueryCompileException ex)
        {
            return [ex.Message];
        }
    }
}

internal static class DataModelImpact
{
    public static async Task<ModelImpactDto> AnalyzeAsync(IApplicationUnitOfWork uow, ITenantContext tenantContext,
        DataModel model, CancellationToken ct)
    {
        var draft = DataModelDefinition.Parse(model.DraftDefinitionJson);
        List<BaseColumn> draftColumns;
        try
        {
            var input = await ModelInputLoader.LoadAsync(uow, model.Id, draft, null, ct);
            draftColumns = ModelBaseBuilder.Build(input, ModelQueryService.CreateContext(tenantContext.TenantId!), new SqlParameterBag())
                .Ordered.ToList();
        }
        catch (QueryCompileException ex)
        {
            return new ModelImpactDto { IsPublished = model.PublishedVersion is not null, Issues = [ex.Message], CanPublish = false };
        }

        if (model.PublishedVersion is not { } version)
            return new ModelImpactDto
            {
                IsPublished = false,
                Changes = draftColumns.Select(c => new ModelChangeDto(c.Key, "added", "Cột mới")).ToList(),
                CanPublish = true,
            };

        var published = await uow.Repository<DataModelField>()
            .GetQueryable(x => x.ModelId == model.Id && x.Version == version)
            .ToListAsync(ct);
        var draftByKey = draftColumns.ToDictionary(c => c.Key, StringComparer.Ordinal);
        var changes = new List<ModelChangeDto>();
        var breaking = new HashSet<string>(StringComparer.Ordinal);
        var soft = new HashSet<string>(StringComparer.Ordinal);

        foreach (var old in published)
        {
            if (!draftByKey.TryGetValue(old.Key, out var now))
            {
                changes.Add(new ModelChangeDto(old.Key, "removed", "Cột bị xoá"));
                breaking.Add(old.Key);
                continue;
            }
            if (ExprTypes.FromDataType(old.DataType) != ExprTypes.FromDataType(now.DataType))
            {
                changes.Add(new ModelChangeDto(old.Key, "type_changed", $"Kiểu {old.DataType} → {now.DataType}"));
                breaking.Add(old.Key);
            }
            else if (old.DataType != now.DataType)
            {
                changes.Add(new ModelChangeDto(old.Key, "format_changed", $"Kiểu {old.DataType} → {now.DataType}"));
                soft.Add(old.Key);
            }
            if (old.Role != now.Role)
            {
                changes.Add(new ModelChangeDto(old.Key, "role_changed", $"Vai trò {old.Role} → {now.Role}"));
                soft.Add(old.Key);
            }
        }
        var publishedKeys = published.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        changes.AddRange(draftColumns.Where(c => !publishedKeys.Contains(c.Key)).Select(c => new ModelChangeDto(c.Key, "added", "Cột mới")));

        var dependencies = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Model && x.TargetId == model.Id && !x.IsDeleted)
            .ToListAsync(ct);
        var dependents = new List<ModelDependentDto>();
        foreach (var dep in dependencies)
        {
            var used = dep.Fields ?? [];
            var hitBreaking = used.Where(breaking.Contains).ToList();
            var hitSoft = used.Where(soft.Contains).ToList();
            if (hitBreaking.Count > 0)
                dependents.Add(new ModelDependentDto(dep.SourceType, dep.SourceId, hitBreaking, "blocking"));
            else if (hitSoft.Count > 0)
                dependents.Add(new ModelDependentDto(dep.SourceType, dep.SourceId, hitSoft, "warning"));
            else
                dependents.Add(new ModelDependentDto(dep.SourceType, dep.SourceId, [], "none"));
        }

        return new ModelImpactDto
        {
            IsPublished = true,
            Changes = changes,
            Dependents = dependents,
            CanPublish = dependents.All(d => d.Severity != "blocking"),
        };
    }
}
