using AppCore.Application.DTOs;
using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Widgets;

public record WidgetListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string WidgetType { get; init; } = null!;
    public Guid? ModelId { get; init; }
    public string? ModelName { get; init; }
    public string Status { get; init; } = null!;
    public int Version { get; init; }
    public string? ThumbnailUrl { get; init; }
    public string[] Tags { get; init; } = [];
    public int UsageCount { get; init; }
    public DateTimeOffset Created { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record WidgetDetailDto : WidgetListItemDto
{
    public QuerySpec? Query { get; init; }
    public JsonElement? Visual { get; init; }
    public JsonElement? Interactions { get; init; }
}

public sealed record WidgetValidationDto
{
    public bool IsValid { get; init; }
    public List<string> Issues { get; init; } = [];
    public List<TabularColumn> Columns { get; init; } = [];
}

public sealed record GetWidgetsQuery : IRequest<PagedResponse<WidgetListItemDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? Search { get; init; }
    public string? WidgetType { get; init; }
    public Guid? ModelId { get; init; }
    public string? Tag { get; init; }
    public string? Status { get; init; }
}

public sealed record GetWidgetQuery(Guid Id) : IRequest<BaseResult<WidgetDetailDto>>;

public record WidgetBody
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string WidgetType { get; init; } = null!;
    public Guid? ModelId { get; init; }
    public QuerySpec? Query { get; init; }
    public JsonElement? Visual { get; init; }
    public JsonElement? Interactions { get; init; }
    public string[]? Tags { get; init; }
    public string? ThumbnailUrl { get; init; }
}

public sealed record CreateWidgetCommand : WidgetBody, IRequest<BaseResult<WidgetDetailDto>>;

public sealed record UpdateWidgetCommand : WidgetBody, IRequest<BaseResult<WidgetDetailDto>>
{
    public Guid Id { get; set; }
}

public sealed record ValidateWidgetCommand : IRequest<BaseResult<WidgetValidationDto>>
{
    public string WidgetType { get; init; } = null!;
    public Guid? ModelId { get; init; }
    public QuerySpec? Query { get; init; }
}

public sealed record DuplicateWidgetCommand(Guid Id) : IRequest<BaseResult<WidgetDetailDto>>;

public sealed record ChangeWidgetStatusCommand : IRequest<BaseResult<WidgetDetailDto>>
{
    public Guid Id { get; set; }
    public string Status { get; init; } = null!;
}

public sealed record DeleteWidgetCommand(Guid Id) : IRequest<BaseResult>;

public sealed class GetWidgetsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetWidgetsQuery, PagedResponse<WidgetListItemDto>>
{
    public async Task<PagedResponse<WidgetListItemDto>> Handle(GetWidgetsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<Widget>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(request.WidgetType))
            query = query.Where(x => x.WidgetType == request.WidgetType);
        if (request.ModelId is { } modelId)
            query = query.Where(x => x.ModelId == modelId);
        if (!string.IsNullOrWhiteSpace(request.Tag))
            query = query.Where(x => x.Tags.Contains(request.Tag));
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);

        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var total = await query.CountAsync(ct);
        var widgets = await query.OrderByDescending(x => x.LastModified ?? x.Created)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        var lookup = await WidgetMapper.LoadLookupAsync(uow, widgets, ct);
        return PagedResponse<WidgetListItemDto>.Ok(new PaginationResponseDto<WidgetListItemDto>(
            widgets.Select(w => WidgetMapper.ToListItem(w, lookup)).ToList(), total, pageNumber, pageSize));
    }
}

public sealed class GetWidgetHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetWidgetQuery, BaseResult<WidgetDetailDto>>
{
    public async Task<BaseResult<WidgetDetailDto>> Handle(GetWidgetQuery request, CancellationToken ct)
    {
        var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult<WidgetDetailDto>.Failure(WidgetRules.NotFound());
        return BaseResult<WidgetDetailDto>.Ok(WidgetMapper.ToDetail(widget, await WidgetMapper.LoadLookupAsync(uow, [widget], ct)));
    }
}

public sealed class ValidateWidgetHandler(IApplicationUnitOfWork uow, IModelQueryService queryService)
    : IRequestHandler<ValidateWidgetCommand, BaseResult<WidgetValidationDto>>
{
    public async Task<BaseResult<WidgetValidationDto>> Handle(ValidateWidgetCommand request, CancellationToken ct)
        => BaseResult<WidgetValidationDto>.Ok(await WidgetRules.ValidateAsync(uow, queryService, request.WidgetType, request.ModelId, request.Query, ct));
}

public sealed class CreateWidgetHandler(IApplicationUnitOfWork uow, IModelQueryService queryService)
    : IRequestHandler<CreateWidgetCommand, BaseResult<WidgetDetailDto>>
{
    public async Task<BaseResult<WidgetDetailDto>> Handle(CreateWidgetCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Widget>();
        var code = request.Code?.Trim() ?? "";
        if (await repo.GetQueryable(x => x.Code == code && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<WidgetDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã widget '{code}' đã tồn tại.", "code"));

        var widget = new Widget { Id = Guid.NewGuid(), Status = StudioStatuses.Draft, Version = 1 };
        var error = await WidgetRules.ApplyAsync(uow, queryService, widget, request, ct);
        if (error is not null)
            return BaseResult<WidgetDetailDto>.Failure(error);

        await repo.AddAsync(widget, ct);
        await WidgetRules.WriteDependenciesAsync(uow, widget, request.Query, ct);
        await uow.SaveChangesAsync();
        return BaseResult<WidgetDetailDto>.Ok(WidgetMapper.ToDetail(widget, await WidgetMapper.LoadLookupAsync(uow, [widget], ct)));
    }
}

public sealed class UpdateWidgetHandler(IApplicationUnitOfWork uow, IModelQueryService queryService)
    : IRequestHandler<UpdateWidgetCommand, BaseResult<WidgetDetailDto>>
{
    public async Task<BaseResult<WidgetDetailDto>> Handle(UpdateWidgetCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Widget>();
        var widget = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult<WidgetDetailDto>.Failure(WidgetRules.NotFound());

        var code = request.Code?.Trim() ?? "";
        if (code != widget.Code && await repo.GetQueryable(x => x.Code == code && x.Id != widget.Id && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<WidgetDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã widget '{code}' đã tồn tại.", "code"));

        var error = await WidgetRules.ApplyAsync(uow, queryService, widget, request, ct);
        if (error is not null)
            return BaseResult<WidgetDetailDto>.Failure(error);
        widget.Version++;

        await repo.UpdateAsync(widget, ct);
        await WidgetRules.WriteDependenciesAsync(uow, widget, request.Query, ct);
        await uow.SaveChangesAsync();
        return BaseResult<WidgetDetailDto>.Ok(WidgetMapper.ToDetail(widget, await WidgetMapper.LoadLookupAsync(uow, [widget], ct)));
    }
}

public sealed class DuplicateWidgetHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<DuplicateWidgetCommand, BaseResult<WidgetDetailDto>>
{
    public async Task<BaseResult<WidgetDetailDto>> Handle(DuplicateWidgetCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Widget>();
        var source = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (source is null)
            return BaseResult<WidgetDetailDto>.Failure(WidgetRules.NotFound());

        var baseCode = source.Code.Length > 90 ? source.Code[..90] : source.Code;
        var taken = await repo.GetQueryable(x => x.Code.StartsWith(baseCode + "_copy") && !x.IsDeleted).Select(x => x.Code).ToListAsync(ct);
        var code = baseCode + "_copy";
        for (var i = 2; taken.Contains(code); i++)
            code = $"{baseCode}_copy{i}";

        var copy = new Widget
        {
            Id = Guid.NewGuid(),
            SubTenantId = source.SubTenantId,
            Code = code,
            Name = $"{source.Name} (bản sao)",
            Description = source.Description,
            WidgetType = source.WidgetType,
            ModelId = source.ModelId,
            QueryJson = source.QueryJson,
            VisualJson = source.VisualJson,
            InteractionsJson = source.InteractionsJson,
            Status = StudioStatuses.Draft,
            Version = 1,
            ThumbnailUrl = source.ThumbnailUrl,
            Tags = source.Tags,
        };
        await repo.AddAsync(copy, ct);
        await WidgetRules.WriteDependenciesAsync(uow, copy, WidgetMapper.ParseQuery(copy.QueryJson), ct);
        await uow.SaveChangesAsync();
        return BaseResult<WidgetDetailDto>.Ok(WidgetMapper.ToDetail(copy, await WidgetMapper.LoadLookupAsync(uow, [copy], ct)));
    }
}

public sealed class ChangeWidgetStatusHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<ChangeWidgetStatusCommand, BaseResult<WidgetDetailDto>>
{
    public async Task<BaseResult<WidgetDetailDto>> Handle(ChangeWidgetStatusCommand request, CancellationToken ct)
    {
        if (!StudioStatuses.All.Contains(request.Status ?? ""))
            return BaseResult<WidgetDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Trạng thái '{request.Status}' không hợp lệ.", "status"));

        var repo = uow.Repository<Widget>();
        var widget = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult<WidgetDetailDto>.Failure(WidgetRules.NotFound());

        var lookup = await WidgetMapper.LoadLookupAsync(uow, [widget], ct);
        if (request.Status == StudioStatuses.Archived && lookup.Usage.GetValueOrDefault(widget.Id) > 0)
            return BaseResult<WidgetDetailDto>.Failure(new Error(ErrorCode.BadRequest,
                "Widget đang được dùng trên dashboard — gỡ khỏi dashboard trước khi lưu trữ."));

        widget.Status = request.Status!;
        await repo.UpdateAsync(widget, ct);
        await uow.SaveChangesAsync();
        return BaseResult<WidgetDetailDto>.Ok(WidgetMapper.ToDetail(widget, lookup));
    }
}

public sealed class DeleteWidgetHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<DeleteWidgetCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteWidgetCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Widget>();
        var widget = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult.Failure(WidgetRules.NotFound());

        var depRepo = uow.Repository<DataDependency>();
        var usedBy = await depRepo
            .GetQueryable(x => x.TargetType == DependencyTypes.Widget && x.TargetId == widget.Id && !x.IsDeleted)
            .Select(x => x.SourceId)
            .Distinct()
            .ToListAsync(ct);
        if (usedBy.Count > 0)
            return BaseResult.Failure(new Error(ErrorCode.BadRequest,
                $"Widget đang được dùng trên {usedBy.Count} dashboard. Gỡ khỏi dashboard trước khi xoá."));

        var ownDeps = await depRepo.GetQueryable(x => x.SourceType == DependencyTypes.Widget && x.SourceId == widget.Id && !x.IsDeleted,
            disableTracking: false).ToListAsync(ct);
        if (ownDeps.Count > 0)
            await depRepo.DeleteRangeAsync(ownDeps, ct);
        await repo.SoftDeleteAsync(widget, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

internal static partial class WidgetRules
{
    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy widget.");

    public static async Task<WidgetValidationDto> ValidateAsync(IApplicationUnitOfWork uow, IModelQueryService queryService,
        string widgetType, Guid? modelId, QuerySpec? spec, CancellationToken ct)
    {
        if (!WidgetTypes.All.Contains(widgetType ?? ""))
            return Invalid($"Loại widget '{widgetType}' không được hỗ trợ.");

        if (modelId is null)
        {
            if (WidgetSlotRules.RequiresModel(widgetType!))
                return Invalid("Chọn mô hình dữ liệu cho widget.");
            return spec is null || IsEmpty(spec)
                ? new WidgetValidationDto { IsValid = true }
                : Invalid("Widget không có model thì không cấu hình trường dữ liệu được.");
        }

        var model = await uow.Repository<DataModel>().GetQueryable(x => x.Id == modelId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (model is null)
            return Invalid("Không tìm thấy mô hình dữ liệu.");
        if (model.PublishedVersion is not { } version)
            return Invalid("Mô hình dữ liệu chưa được xuất bản — xuất bản model trước khi tạo widget.");

        var fields = await uow.Repository<DataModelField>()
            .GetQueryable(x => x.ModelId == model.Id && x.Version == version && !x.IsHidden)
            .Select(x => new SlotFieldInfo(x.Key, x.DataType, x.Role, x.DefaultAgg))
            .ToListAsync(ct);
        var metricCodes = await uow.Repository<Metric>()
            .GetQueryable(x => (x.ModelId == model.Id || x.ModelId == null) && x.Status == "active" && !x.IsDeleted)
            .Select(x => x.Code)
            .ToListAsync(ct);

        var issues = WidgetSlotRules.Validate(widgetType!, spec, fields.ToDictionary(f => f.Key), metricCodes.ToHashSet());
        if (issues.Count > 0 || spec is null)
            return new WidgetValidationDto { IsValid = issues.Count == 0, Issues = issues };

        var compiled = await queryService.ValidateAsync(new ModelQueryRequest { ModelId = model.Id, Spec = spec, IsAdmin = true }, ct);
        return compiled.Success
            ? new WidgetValidationDto { IsValid = true, Columns = compiled.Data }
            : new WidgetValidationDto { IsValid = false, Issues = compiled.Errors.Select(e => e.Description).ToList() };
    }

    public static async Task<Error?> ApplyAsync(IApplicationUnitOfWork uow, IModelQueryService queryService,
        Widget widget, WidgetBody body, CancellationToken ct)
    {
        var code = body.Code?.Trim() ?? "";
        if (!CodePattern().IsMatch(code))
            return new Error(ErrorCode.FieldDataInvalid, "Mã widget chỉ gồm chữ thường, số, gạch dưới và bắt đầu bằng chữ.", "code");
        if (string.IsNullOrWhiteSpace(body.Name) || body.Name.Length > 200)
            return new Error(ErrorCode.FieldDataInvalid, "Tên widget bắt buộc, tối đa 200 ký tự.", "name");
        if (body.Tags is { Length: > 20 } || body.Tags?.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 50) == true)
            return new Error(ErrorCode.FieldDataInvalid, "Tối đa 20 thẻ, mỗi thẻ 1–50 ký tự.", "tags");

        var validation = await ValidateAsync(uow, queryService, body.WidgetType, body.ModelId, body.Query, ct);
        if (!validation.IsValid)
            return new Error(ErrorCode.InvalidQuery, string.Join(" ", validation.Issues), "query");

        if (AiCommentaryConfig.FromInteractions(body.Interactions) is { Enabled: true } aiCommentary)
        {
            var fields = body.ModelId is { } modelId ? await AiCommentaryModelFields.LoadAsync(uow, modelId, ct) : [];
            if (AiCommentaryRules.Validate(aiCommentary, body.WidgetType, body.ModelId, body.Query, fields) is { } aiError)
                return new Error(ErrorCode.FieldDataInvalid, aiError, "interactions.aiCommentary");
        }

        widget.Code = code;
        widget.Name = body.Name.Trim();
        widget.Description = body.Description;
        widget.WidgetType = body.WidgetType;
        widget.ModelId = body.ModelId;
        widget.QueryJson = body.Query is null ? null : JsonSerializer.Serialize(body.Query, WidgetMapper.Json);
        widget.VisualJson = body.Visual is { ValueKind: JsonValueKind.Object } v ? v.GetRawText() : null;
        widget.InteractionsJson = body.Interactions is { ValueKind: JsonValueKind.Object } i ? i.GetRawText() : null;
        widget.Tags = body.Tags?.Select(t => t.Trim()).Distinct().ToArray() ?? [];
        widget.ThumbnailUrl = body.ThumbnailUrl;
        return null;
    }

    public static async Task WriteDependenciesAsync(IApplicationUnitOfWork uow, Widget widget, QuerySpec? spec, CancellationToken ct)
    {
        var depRepo = uow.Repository<DataDependency>();
        var old = await depRepo.GetQueryable(x => x.SourceType == DependencyTypes.Widget && x.SourceId == widget.Id && !x.IsDeleted,
            disableTracking: false).ToListAsync(ct);
        if (old.Count > 0)
            await depRepo.DeleteRangeAsync(old, ct);
        if (widget.ModelId is not { } modelId || spec is null)
            return;

        await depRepo.AddAsync(new DataDependency
        {
            Id = Guid.NewGuid(),
            SourceType = DependencyTypes.Widget,
            SourceId = widget.Id,
            TargetType = DependencyTypes.Model,
            TargetId = modelId,
            Fields = WidgetSlotRules.UsedFields(spec).ToArray(),
        }, ct);
    }

    private static bool IsEmpty(QuerySpec spec)
        => spec.Dimensions.Count == 0 && spec.Measures.Count == 0 && spec.Breakdown is null && spec.Filters.Count == 0;

    private static WidgetValidationDto Invalid(string issue) => new() { IsValid = false, Issues = [issue] };

    [GeneratedRegex("^[a-z][a-z0-9_]{0,99}$")]
    private static partial Regex CodePattern();
}

internal static class WidgetMapper
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public sealed record Lookup(Dictionary<Guid, string> ModelNames, Dictionary<Guid, int> Usage);

    public static async Task<Lookup> LoadLookupAsync(IApplicationUnitOfWork uow, IReadOnlyCollection<Widget> widgets, CancellationToken ct)
    {
        var modelIds = widgets.Where(w => w.ModelId is not null).Select(w => w.ModelId!.Value).Distinct().ToList();
        var widgetIds = widgets.Select(w => w.Id).ToList();
        var names = await uow.Repository<DataModel>()
            .GetQueryable(x => modelIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var usage = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Widget && widgetIds.Contains(x.TargetId)
                && x.SourceType == DependencyTypes.Dashboard && !x.IsDeleted)
            .GroupBy(x => x.TargetId)
            .Select(g => new { g.Key, Count = g.Select(d => d.SourceId).Distinct().Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return new Lookup(names, usage);
    }

    public static WidgetListItemDto ToListItem(Widget w, Lookup lookup) => new()
    {
        Id = w.Id,
        Code = w.Code,
        Name = w.Name,
        Description = w.Description,
        WidgetType = w.WidgetType,
        ModelId = w.ModelId,
        ModelName = w.ModelId is { } id ? lookup.ModelNames.GetValueOrDefault(id) : null,
        Status = w.Status,
        Version = w.Version,
        ThumbnailUrl = w.ThumbnailUrl,
        Tags = w.Tags,
        UsageCount = lookup.Usage.GetValueOrDefault(w.Id),
        Created = w.Created,
        LastModified = w.LastModified,
    };

    public static WidgetDetailDto ToDetail(Widget w, Lookup lookup)
    {
        var item = ToListItem(w, lookup);
        return new WidgetDetailDto
        {
            Id = item.Id,
            Code = item.Code,
            Name = item.Name,
            Description = item.Description,
            WidgetType = item.WidgetType,
            ModelId = item.ModelId,
            ModelName = item.ModelName,
            Status = item.Status,
            Version = item.Version,
            ThumbnailUrl = item.ThumbnailUrl,
            Tags = item.Tags,
            UsageCount = item.UsageCount,
            Created = item.Created,
            LastModified = item.LastModified,
            Query = ParseQuery(w.QueryJson),
            Visual = ParseElement(w.VisualJson),
            Interactions = ParseElement(w.InteractionsJson),
        };
    }

    public static QuerySpec? ParseQuery(string? json)
        => string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<QuerySpec>(json, Json);

    private static JsonElement? ParseElement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
