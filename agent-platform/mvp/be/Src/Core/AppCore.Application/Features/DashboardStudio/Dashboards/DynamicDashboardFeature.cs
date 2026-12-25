using AppCore.Application.DTOs;
using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Metrics;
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
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Dashboards;

public record DashboardListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Icon { get; init; }
    public Guid? AppId { get; init; }
    public string Status { get; init; } = null!;
    public int? PublishedVersion { get; init; }
    public bool HasUnpublishedChanges { get; init; }
    public bool IsTemplate { get; init; }
    public int ItemCount { get; init; }
    public List<string> UsedInApps { get; init; } = [];
    public List<string> Departments { get; init; } = [];
    public DashboardLockDto? Lock { get; init; }
    public DateTimeOffset Created { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record DashboardDetailDto : DashboardListItemDto
{
    public DashboardDraft Draft { get; init; } = new();
    public JsonElement? Settings { get; init; }
    public List<DashboardWidgetRefDto> Widgets { get; init; } = [];
}

public sealed record DashboardWidgetRefDto(Guid Id, string Code, string Name, string WidgetType, int Version, Guid? ModelId, string Status, bool IsDeleted);

public sealed record DashboardLockDto(string UserId, string UserName, DateTimeOffset LockedAt, DateTimeOffset ExpiresAt, bool IsMine);

public sealed record DashboardVersionDto(int Version, DateTimeOffset PublishedAt, string? ChangeNote, int ItemCount, bool IsCurrent);

public sealed record GetDashboardsQuery : IRequest<PagedResponse<DashboardListItemDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? Search { get; init; }
    public string? Status { get; init; }
    public Guid? AppId { get; init; }
    public bool? IsTemplate { get; init; }
}

public sealed record GetDashboardQuery(Guid Id) : IRequest<BaseResult<DashboardDetailDto>>;

public sealed record CreateDashboardCommand : IRequest<BaseResult<DashboardDetailDto>>
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Icon { get; init; }
    public Guid? AppId { get; init; }
    public Guid? TemplateId { get; init; }
}

public sealed record UpdateDashboardMetaCommand : IRequest<BaseResult<DashboardDetailDto>>
{
    public Guid Id { get; set; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Icon { get; init; }
    public Guid? AppId { get; init; }
    public JsonElement? Settings { get; init; }
    public bool IsTemplate { get; init; }
}

public sealed record SaveDashboardDraftCommand : IRequest<BaseResult<DashboardDetailDto>>
{
    public Guid Id { get; set; }
    public DashboardDraft Draft { get; init; } = new();
}

public sealed record DuplicateDashboardCommand(Guid Id) : IRequest<BaseResult<DashboardDetailDto>>;

public sealed record LockDashboardCommand : IRequest<BaseResult<DashboardLockDto>>
{
    public Guid Id { get; set; }
    public bool Takeover { get; init; }
}

public sealed record UnlockDashboardCommand(Guid Id) : IRequest<BaseResult>;

public sealed record PublishDashboardCommand : IRequest<BaseResult<DashboardDetailDto>>
{
    public Guid Id { get; set; }
    public string? ChangeNote { get; init; }
}

public sealed record GetDashboardVersionsQuery(Guid Id) : IRequest<BaseResult<List<DashboardVersionDto>>>;

public sealed record GetDashboardVersionQuery(Guid Id, int Version) : IRequest<BaseResult<DashboardSnapshot>>;

public sealed record RestoreDashboardVersionCommand(Guid Id, int Version) : IRequest<BaseResult<DashboardDetailDto>>;

public sealed record ChangeDashboardStatusCommand : IRequest<BaseResult<DashboardDetailDto>>
{
    public Guid Id { get; set; }
    public string Status { get; init; } = null!;
}

public sealed record DeleteDashboardCommand(Guid Id) : IRequest<BaseResult>;

public sealed record PreviewDashboardItemDataCommand : IRequest<BaseResult<TabularResult>>
{
    public Guid Id { get; set; }
    public Guid ItemId { get; set; }
    public Dictionary<string, JsonElement>? Filters { get; init; }
    public int? Offset { get; init; }
    public int? Limit { get; init; }
    public List<QuerySort>? Sort { get; init; }
    public string? AsDepartment { get; init; }
}

public sealed record GetDashboardFilterOptionsQuery : IRequest<BaseResult<List<FilterOptionDto>>>
{
    public Guid Id { get; set; }
    public string Key { get; set; } = null!;
    public string? Search { get; init; }
    public Dictionary<string, JsonElement>? ParentValues { get; init; }
    public int PageSize { get; init; } = 50;
}

public sealed record FilterOptionDto(object? Value, string Label, long? Count);

public sealed class GetDashboardsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetDashboardsQuery, PagedResponse<DashboardListItemDto>>
{
    public async Task<PagedResponse<DashboardListItemDto>> Handle(GetDashboardsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<DynamicDashboard>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);
        if (request.AppId is { } appId)
            query = query.Where(x => x.AppId == appId);
        if (request.IsTemplate is { } template)
            query = query.Where(x => x.IsTemplate == template);

        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var total = await query.CountAsync(ct);
        var dashboards = await query.OrderByDescending(x => x.LastModified ?? x.Created)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var usage = await DashboardRules.LoadUsageAsync(uow, dashboards.Select(d => d.Id).ToList(), ct);
        return PagedResponse<DashboardListItemDto>.Ok(new PaginationResponseDto<DashboardListItemDto>(
            dashboards.Select(d => DashboardRules.ToListItem(d, usage, null)).ToList(), total, pageNumber, pageSize));
    }
}

public sealed class GetDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<GetDashboardQuery, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(GetDashboardQuery request, CancellationToken ct)
    {
        var dashboard = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        return dashboard is null
            ? BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound())
            : BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class CreateDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<CreateDashboardCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(CreateDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        if (DashboardRules.CheckMeta(request.Code, request.Name) is { } invalid)
            return BaseResult<DashboardDetailDto>.Failure(invalid);
        var code = request.Code.Trim();
        if (await repo.GetQueryable(x => x.Code == code && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Slug '{code}' đã được dùng.", "code"));
        if (request.AppId is { } appId && !await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == appId && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Ứng dụng không tồn tại.", "appId"));

        var draft = new DashboardDraft();
        string? settings = null;
        if (request.TemplateId is { } templateId)
        {
            var template = await repo.GetQueryable(x => x.Id == templateId && !x.IsDeleted).FirstOrDefaultAsync(ct);
            if (template is null)
                return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy dashboard mẫu."));
            draft = DashboardRules.CloneWithNewIds(DashboardDraft.Parse(template.DraftLayoutJson));
            settings = template.SettingsJson;
        }

        var dashboard = new DynamicDashboard
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description,
            Icon = request.Icon,
            AppId = request.AppId,
            Status = StudioStatuses.Draft,
            DraftLayoutJson = draft.ToJson(),
            SettingsJson = settings,
            HasUnpublishedChanges = true,
        };
        await repo.AddAsync(dashboard, ct);
        await DashboardRules.SyncRowsAsync(uow, dashboard.Id, draft, ct);
        await DashboardRules.RewriteDependenciesAsync(uow, dashboard, draft, null, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class UpdateDashboardMetaHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<UpdateDashboardMetaCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(UpdateDashboardMetaCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());
        if (DashboardRules.CheckMeta(request.Code, request.Name) is { } invalid)
            return BaseResult<DashboardDetailDto>.Failure(invalid);
        var code = request.Code.Trim();
        if (code != dashboard.Code && await repo.GetQueryable(x => x.Code == code && x.Id != dashboard.Id && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Slug '{code}' đã được dùng.", "code"));
        if (request.AppId is { } appId && !await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == appId && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Ứng dụng không tồn tại.", "appId"));

        dashboard.Code = code;
        dashboard.Name = request.Name.Trim();
        dashboard.Description = request.Description;
        dashboard.Icon = request.Icon;
        dashboard.AppId = request.AppId;
        dashboard.IsTemplate = request.IsTemplate;
        if (request.Settings is { ValueKind: JsonValueKind.Object } settings)
        {
            dashboard.SettingsJson = settings.GetRawText();
            dashboard.HasUnpublishedChanges = true;
        }
        await repo.UpdateAsync(dashboard, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class SaveDashboardDraftHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user, IUserService userService)
    : IRequestHandler<SaveDashboardDraftCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(SaveDashboardDraftCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());
        if (dashboard.Status == StudioStatuses.Archived)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.BadRequest, "Dashboard đã lưu trữ chỉ đọc — khôi phục trước khi sửa."));
        if (DashboardRules.LockedByOther(dashboard, user.UserId) is { } locked)
            return BaseResult<DashboardDetailDto>.Failure(locked);

        var draft = request.Draft ?? new DashboardDraft();
        var issues = DashboardLayoutRules.Validate(draft, await DashboardRules.LoadWidgetTypesAsync(uow, draft, ct));
        if (issues.Count > 0)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.InvalidDashboardLayout, string.Join(" ", issues.Take(10)), "draft"));

        dashboard.DraftLayoutJson = draft.ToJson();
        dashboard.HasUnpublishedChanges = true;
        await DashboardRules.TakeLockAsync(dashboard, user, userService);
        await repo.UpdateAsync(dashboard, ct);
        await DashboardRules.SyncRowsAsync(uow, dashboard.Id, draft, ct);
        await DashboardRules.RewriteDependenciesAsync(uow, dashboard, draft, await DashboardRules.LoadPublishedSnapshotAsync(uow, dashboard, ct), ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class DuplicateDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<DuplicateDashboardCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(DuplicateDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var source = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (source is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());

        var baseCode = source.Code.Length > 90 ? source.Code[..90] : source.Code;
        var taken = await repo.GetQueryable(x => x.Code.StartsWith(baseCode + "-copy") && !x.IsDeleted).Select(x => x.Code).ToListAsync(ct);
        var code = baseCode + "-copy";
        for (var i = 2; taken.Contains(code); i++)
            code = $"{baseCode}-copy{i}";

        var draft = DashboardRules.CloneWithNewIds(DashboardDraft.Parse(source.DraftLayoutJson));
        var copy = new DynamicDashboard
        {
            Id = Guid.NewGuid(),
            SubTenantId = source.SubTenantId,
            AppId = source.AppId,
            Code = code,
            Name = $"{source.Name} (bản sao)",
            Description = source.Description,
            Icon = source.Icon,
            Status = StudioStatuses.Draft,
            DraftLayoutJson = draft.ToJson(),
            SettingsJson = source.SettingsJson,
            HasUnpublishedChanges = true,
        };
        await repo.AddAsync(copy, ct);
        await DashboardRules.SyncRowsAsync(uow, copy.Id, draft, ct);
        await DashboardRules.RewriteDependenciesAsync(uow, copy, draft, null, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, copy, user.UserId, ct));
    }
}

public sealed class LockDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user, IUserService userService)
    : IRequestHandler<LockDashboardCommand, BaseResult<DashboardLockDto>>
{
    public async Task<BaseResult<DashboardLockDto>> Handle(LockDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardLockDto>.Failure(DashboardRules.NotFound());
        if (!request.Takeover && DashboardRules.LockedByOther(dashboard, user.UserId) is { } locked)
            return BaseResult<DashboardLockDto>.Failure(locked);

        await DashboardRules.TakeLockAsync(dashboard, user, userService);
        await repo.UpdateAsync(dashboard, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardLockDto>.Ok(DashboardRules.LockOf(dashboard, user.UserId)!);
    }
}

public sealed class UnlockDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user) : IRequestHandler<UnlockDashboardCommand, BaseResult>
{
    public async Task<BaseResult> Handle(UnlockDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult.Failure(DashboardRules.NotFound());
        if (dashboard.LockedBy == user.UserId)
        {
            dashboard.LockedBy = null;
            dashboard.LockedByName = null;
            dashboard.LockedAt = null;
            await repo.UpdateAsync(dashboard, ct);
            await uow.SaveChangesAsync();
        }
        return BaseResult.Ok();
    }
}

public sealed class PublishDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<PublishDashboardCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(PublishDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());
        if (dashboard.Status == StudioStatuses.Archived)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.BadRequest, "Dashboard đã lưu trữ — khôi phục trước khi xuất bản."));
        if (DashboardRules.LockedByOther(dashboard, user.UserId) is { } locked)
            return BaseResult<DashboardDetailDto>.Failure(locked);

        var draft = DashboardDraft.Parse(dashboard.DraftLayoutJson);
        var issues = DashboardLayoutRules.Validate(draft, await DashboardRules.LoadWidgetTypesAsync(uow, draft, ct));

        var widgetIds = draft.Items.Where(i => i.WidgetId is not null).Select(i => i.WidgetId!.Value).Distinct().ToList();
        var widgets = await uow.Repository<Widget>().GetQueryable(x => widgetIds.Contains(x.Id) && !x.IsDeleted).ToListAsync(ct);
        var modelIds = widgets.Where(w => w.ModelId is not null).Select(w => w.ModelId!.Value).Distinct().ToList();
        var models = await uow.Repository<DataModel>().GetQueryable(x => modelIds.Contains(x.Id) && !x.IsDeleted).ToListAsync(ct);
        foreach (var widget in widgets)
        {
            if (widget.Status == StudioStatuses.Archived)
                issues.Add($"Widget \"{widget.Name}\" đã lưu trữ — gỡ khỏi dashboard hoặc chuyển trạng thái.");
            if (widget.ModelId is { } mid && models.FirstOrDefault(m => m.Id == mid)?.PublishedVersion is null)
                issues.Add($"Widget \"{widget.Name}\" dùng mô hình dữ liệu chưa xuất bản.");
        }
        if (issues.Count > 0)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.InvalidDashboardLayout,
                "Không xuất bản được: " + string.Join(" ", issues.Distinct().Take(10))));

        var version = (await uow.Repository<DashboardVersion>().GetQueryable(x => x.DashboardId == dashboard.Id)
            .MaxAsync(x => (int?)x.Version, ct) ?? 0) + 1;
        var snapshot = new DashboardSnapshot
        {
            Version = version,
            PublishedAt = DateTimeOffset.UtcNow,
            Draft = draft with { Settings = DashboardRules.ParseElement(dashboard.SettingsJson) ?? draft.Settings },
            Widgets = widgets.ToDictionary(w => w.Id, w => new SnapshotWidget
            {
                Id = w.Id,
                Code = w.Code,
                Name = w.Name,
                WidgetType = w.WidgetType,
                Version = w.Version,
                ModelId = w.ModelId,
                Query = WidgetMapper.ParseQuery(w.QueryJson),
                Visual = DashboardRules.ParseElement(w.VisualJson),
                Interactions = DashboardRules.ParseElement(w.InteractionsJson),
            }),
            Models = models.ToDictionary(m => m.Id, m => m.PublishedVersion!.Value),
        };

        await uow.Repository<DashboardVersion>().AddAsync(new DashboardVersion
        {
            Id = Guid.NewGuid(),
            DashboardId = dashboard.Id,
            Version = version,
            SnapshotJson = snapshot.ToJson(),
            PublishedBy = Guid.TryParse(user.UserId, out var by) ? by : null,
            PublishedAt = snapshot.PublishedAt,
            ChangeNote = string.IsNullOrWhiteSpace(request.ChangeNote) ? null : request.ChangeNote.Trim(),
        }, ct);
        dashboard.PublishedVersion = version;
        dashboard.HasUnpublishedChanges = false;
        if (dashboard.Status == StudioStatuses.Draft)
            dashboard.Status = StudioStatuses.Published;
        await repo.UpdateAsync(dashboard, ct);
        await DashboardRules.RewriteDependenciesAsync(uow, dashboard, draft, snapshot, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class GetDashboardVersionsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetDashboardVersionsQuery, BaseResult<List<DashboardVersionDto>>>
{
    public async Task<BaseResult<List<DashboardVersionDto>>> Handle(GetDashboardVersionsQuery request, CancellationToken ct)
    {
        var dashboard = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<List<DashboardVersionDto>>.Failure(DashboardRules.NotFound());
        var versions = await uow.Repository<DashboardVersion>().GetQueryable(x => x.DashboardId == dashboard.Id)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
        return BaseResult<List<DashboardVersionDto>>.Ok(versions.Select(v => new DashboardVersionDto(
            v.Version, v.PublishedAt, v.ChangeNote, DashboardSnapshot.Parse(v.SnapshotJson).Draft.Items.Count,
            v.Version == dashboard.PublishedVersion)).ToList());
    }
}

public sealed class GetDashboardVersionHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetDashboardVersionQuery, BaseResult<DashboardSnapshot>>
{
    public async Task<BaseResult<DashboardSnapshot>> Handle(GetDashboardVersionQuery request, CancellationToken ct)
    {
        var json = await uow.Repository<DashboardVersion>().GetQueryable(x => x.DashboardId == request.Id && x.Version == request.Version)
            .Select(x => x.SnapshotJson).FirstOrDefaultAsync(ct);
        return json is null
            ? BaseResult<DashboardSnapshot>.Failure(new Error(ErrorCode.NotFound, $"Không có phiên bản {request.Version}."))
            : BaseResult<DashboardSnapshot>.Ok(DashboardSnapshot.Parse(json));
    }
}

public sealed class RestoreDashboardVersionHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user, IUserService userService)
    : IRequestHandler<RestoreDashboardVersionCommand, BaseResult<DashboardDetailDto>>
{
    public async Task<BaseResult<DashboardDetailDto>> Handle(RestoreDashboardVersionCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());
        if (DashboardRules.LockedByOther(dashboard, user.UserId) is { } locked)
            return BaseResult<DashboardDetailDto>.Failure(locked);
        var json = await uow.Repository<DashboardVersion>().GetQueryable(x => x.DashboardId == dashboard.Id && x.Version == request.Version)
            .Select(x => x.SnapshotJson).FirstOrDefaultAsync(ct);
        if (json is null)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.NotFound, $"Không có phiên bản {request.Version}."));

        var snapshot = DashboardSnapshot.Parse(json);
        var draft = snapshot.Draft with { Settings = null };
        dashboard.DraftLayoutJson = draft.ToJson();
        if (snapshot.Draft.Settings is { ValueKind: JsonValueKind.Object } settings)
            dashboard.SettingsJson = settings.GetRawText();
        dashboard.HasUnpublishedChanges = true;
        await DashboardRules.TakeLockAsync(dashboard, user, userService);
        await repo.UpdateAsync(dashboard, ct);
        await DashboardRules.SyncRowsAsync(uow, dashboard.Id, draft, ct);
        await DashboardRules.RewriteDependenciesAsync(uow, dashboard, draft, await DashboardRules.LoadPublishedSnapshotAsync(uow, dashboard, ct), ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class ChangeDashboardStatusHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<ChangeDashboardStatusCommand, BaseResult<DashboardDetailDto>>
{
    private static readonly Dictionary<string, string[]> Transitions = new()
    {
        [StudioStatuses.Draft] = [StudioStatuses.Archived],
        [StudioStatuses.Published] = [StudioStatuses.Hidden, StudioStatuses.Archived],
        [StudioStatuses.Hidden] = [StudioStatuses.Published, StudioStatuses.Archived],
        [StudioStatuses.Archived] = [StudioStatuses.Draft],
    };

    public async Task<BaseResult<DashboardDetailDto>> Handle(ChangeDashboardStatusCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<DashboardDetailDto>.Failure(DashboardRules.NotFound());
        var to = request.Status ?? "";
        if (!Transitions.TryGetValue(dashboard.Status, out var allowed) || !allowed.Contains(to))
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.BadRequest,
                $"Không chuyển được từ '{dashboard.Status}' sang '{to}'." + (dashboard.Status == StudioStatuses.Draft && to == StudioStatuses.Published ? " Dùng nút Xuất bản." : "")));
        if (to == StudioStatuses.Published && dashboard.PublishedVersion is null)
            return BaseResult<DashboardDetailDto>.Failure(new Error(ErrorCode.BadRequest, "Dashboard chưa có bản xuất bản."));

        dashboard.Status = to;
        await repo.UpdateAsync(dashboard, ct);
        await uow.SaveChangesAsync();
        return BaseResult<DashboardDetailDto>.Ok(await DashboardRules.ToDetailAsync(uow, dashboard, user.UserId, ct));
    }
}

public sealed class DeleteDashboardHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user) : IRequestHandler<DeleteDashboardCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteDashboardCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DynamicDashboard>();
        var dashboard = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult.Failure(DashboardRules.NotFound());
        if (dashboard.Status is not (StudioStatuses.Draft or StudioStatuses.Archived))
            return BaseResult.Failure(new Error(ErrorCode.BadRequest, "Chỉ xoá được dashboard nháp hoặc đã lưu trữ."));
        var menus = await uow.Repository<MenuNode>().GetQueryable(x => x.DashboardId == dashboard.Id && !x.IsDeleted).CountAsync(ct);
        if (menus > 0)
            return BaseResult.Failure(new Error(ErrorCode.BadRequest, $"Dashboard đang có trong {menus} menu — gỡ khỏi menu trước khi xoá."));

        await DashboardRules.SyncRowsAsync(uow, dashboard.Id, new DashboardDraft(), ct);
        var deps = await uow.Repository<DataDependency>().GetQueryable(x => x.SourceType == DependencyTypes.Dashboard && x.SourceId == dashboard.Id, disableTracking: false).ToListAsync(ct);
        if (deps.Count > 0)
            await uow.Repository<DataDependency>().DeleteRangeAsync(deps, ct);
        await repo.SoftDeleteAsync(dashboard, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class PreviewDashboardItemDataHandler(IApplicationUnitOfWork uow, IModelQueryService queryService)
    : IRequestHandler<PreviewDashboardItemDataCommand, BaseResult<TabularResult>>
{
    public async Task<BaseResult<TabularResult>> Handle(PreviewDashboardItemDataCommand request, CancellationToken ct)
    {
        var dashboard = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<TabularResult>.Failure(DashboardRules.NotFound());
        var draft = DashboardDraft.Parse(dashboard.DraftLayoutJson);
        var item = draft.Items.FirstOrDefault(i => i.Id == request.ItemId);
        if (item?.WidgetId is not { } widgetId)
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.NotFound, "Item không phải widget dữ liệu."));

        var department = request.AsDepartment is null ? null : Domain.Enums.DepartmentEnums.Normalize(request.AsDepartment);
        if (request.AsDepartment is not null && department is null)
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Phòng ban '{request.AsDepartment}' không hợp lệ."));
        if (department is not null && item.Visibility is { Departments.Count: > 0 } vis && !vis.Departments.Contains(department))
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.NoPermission, "Phòng ban này không được xem item."));

        var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == widgetId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (widget?.ModelId is not { } modelId || WidgetMapper.ParseQuery(widget.QueryJson) is not { } spec)
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.NotFound, "Widget không có cấu hình dữ liệu."));

        var scope = department is null ? ViewerDataScope.Unrestricted : ViewerDataScope.Unrestricted with { DepartmentCodes = [department] };
        return await DashboardItemData.ExecuteAsync(queryService, modelId, spec, item.Id, draft.Filters, request.Filters,
            request.Offset, request.Limit, request.Sort, scope, ct, pivot: widget.WidgetType == WidgetTypes.Pivot);
    }
}

public sealed class GetDashboardFilterOptionsHandler(IApplicationUnitOfWork uow, IMediator mediator)
    : IRequestHandler<GetDashboardFilterOptionsQuery, BaseResult<List<FilterOptionDto>>>
{
    public async Task<BaseResult<List<FilterOptionDto>>> Handle(GetDashboardFilterOptionsQuery request, CancellationToken ct)
    {
        var dashboard = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (dashboard is null)
            return BaseResult<List<FilterOptionDto>>.Failure(DashboardRules.NotFound());
        return await DashboardItemData.FilterOptionsAsync(mediator, DashboardDraft.Parse(dashboard.DraftLayoutJson).Filters,
            request.Key, request.Search, request.ParentValues, request.PageSize, useDraft: false, ViewerDataScope.Unrestricted, ct);
    }
}

public static class DashboardItemData
{
    public static async Task<BaseResult<TabularResult>> ExecuteAsync(IModelQueryService queryService, Guid modelId, QuerySpec spec,
        Guid itemId, IReadOnlyList<DashboardDraftFilter> filters, IReadOnlyDictionary<string, JsonElement>? values,
        int? offset, int? limit, List<QuerySort>? sort, ViewerDataScope scope, CancellationToken ct, bool forExport = false,
        bool pivot = false)
    {
        var merged = DashboardFilterMerger.Apply(spec, itemId, filters, values);
        if (merged.MissingRequired.Count > 0)
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.InvalidFilter, $"Chọn giá trị cho filter bắt buộc: {string.Join(", ", merged.MissingRequired)}."));

        var final = merged.Spec;
        if (offset is not null) final = final with { Offset = Math.Max(0, offset.Value) };
        if (limit is not null) final = final with { Limit = limit };
        if (sort is { Count: > 0 }) final = final with { Sort = sort };

        var result = await queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = modelId,
            Spec = final,
            SubTenantId = scope.SubTenantId,
            DepartmentCodes = scope.DepartmentCodes,
            HidePii = scope.HidePii,
            IsAdmin = scope.IsAdmin,
            ForExport = forExport,
        }, ct);

        if (!result.Success || !pivot || final.Breakdown is null || final.Dimensions.Count == 0)
            return result;

        var transformed = PivotTable.Transform(result.Data, final.Dimensions.Count);
        return BaseResult<TabularResult>.Ok(transformed with { Meta = transformed.Meta with { Pivoted = true } });
    }

    public static async Task<BaseResult<List<FilterOptionDto>>> FilterOptionsAsync(IMediator mediator, IReadOnlyList<DashboardDraftFilter> filters,
        string key, string? search, IReadOnlyDictionary<string, JsonElement>? parentValues, int pageSize, bool useDraft, ViewerDataScope scope,
        CancellationToken ct)
    {
        var filter = filters.FirstOrDefault(f => f.Key == key);
        if (filter is null)
            return BaseResult<List<FilterOptionDto>>.Failure(new Error(ErrorCode.NotFound, $"Không có filter '{key}'."));
        var source = filter.OptionsSource;
        if (source?.Options is { } options)
        {
            var term = search?.Trim().ToLower();
            return BaseResult<List<FilterOptionDto>>.Ok(options
                .Where(o => string.IsNullOrEmpty(term) || o.Label.ToLower().Contains(term) || o.Value.ToLower().Contains(term))
                .Take(Math.Clamp(pageSize, 1, 500))
                .Select(o => new FilterOptionDto(o.Value, o.Label, null)).ToList());
        }
        if (source?.ModelId is not { } modelId || string.IsNullOrWhiteSpace(source.Field))
            return BaseResult<List<FilterOptionDto>>.Ok([]);

        var extra = new List<QueryFilter>();
        foreach (var parentKey in filter.DependsOn)
        {
            var parent = filters.FirstOrDefault(f => f.Key == parentKey);
            if (parent?.OptionsSource?.ModelId != modelId || parent.OptionsSource.Field is not { } parentField)
                continue;
            if (parentValues is not null && parentValues.TryGetValue(parentKey, out var pv) && DashboardFilterMerger.HasValue(pv))
                extra.AddRange(DashboardFilterMerger.ToClauses(parent.Type, parentField, pv));
        }

        var result = await mediator.Send<GetFieldValuesQuery, BaseResult<List<FieldValueDto>>>(new GetFieldValuesQuery
        {
            ModelId = modelId,
            Field = source.Field,
            Search = search,
            PageSize = pageSize,
            UseDraft = useDraft,
            ExtraFilters = extra,
            Scope = scope,
        }, ct);
        return result.Success
            ? BaseResult<List<FilterOptionDto>>.Ok(result.Data.Select(v => new FilterOptionDto(v.Value, LabelOf(v.Value), v.Count)).ToList())
            : BaseResult<List<FilterOptionDto>>.Failure(result.Errors);
    }

    public static string LabelOf(object? value)
    {
        switch (value)
        {
            case null:
                return "(trống)";
            case JsonElement { ValueKind: JsonValueKind.String } s:
                return s.GetString() ?? "";
            case JsonElement { ValueKind: JsonValueKind.Object } o:
                foreach (var name in new[] { "name", "text", "label", "title" })
                    if (o.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String)
                        return p.GetString()!;
                return o.GetRawText();
            case JsonElement { ValueKind: JsonValueKind.Array } a:
                return string.Join(", ", a.EnumerateArray().Select(e => LabelOf(e)));
            case JsonElement e:
                return e.GetRawText();
            case bool b:
                return b ? "Có" : "Không";
            case IFormattable f:
                return f.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
            default:
                return value.ToString() ?? "";
        }
    }
}

internal static partial class DashboardRules
{
    public static readonly TimeSpan LockTtl = TimeSpan.FromMinutes(5);

    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy dashboard.");

    public static Error? CheckMeta(string? code, string? name)
    {
        if (!SlugPattern().IsMatch(code?.Trim() ?? ""))
            return new Error(ErrorCode.FieldDataInvalid, "Slug gồm chữ thường, số, gạch ngang; bắt đầu bằng chữ hoặc số (tối đa 100 ký tự).", "code");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
            return new Error(ErrorCode.FieldDataInvalid, "Tên dashboard bắt buộc, tối đa 200 ký tự.", "name");
        return null;
    }

    public static bool LockActive(DynamicDashboard d) => d.LockedBy is not null && d.LockedAt is { } at && at + LockTtl > DateTimeOffset.UtcNow;

    public static Error? LockedByOther(DynamicDashboard d, string? userId)
        => LockActive(d) && d.LockedBy != userId
            ? new Error(ErrorCode.DashboardLocked, $"{d.LockedByName ?? "Người khác"} đang chỉnh dashboard này — mở chế độ chỉ đọc hoặc tiếp quản.")
            : null;

    public static async Task TakeLockAsync(DynamicDashboard d, IAuthenticatedUserService user, IUserService userService)
    {
        if (d.LockedBy != user.UserId || d.LockedByName is null)
        {
            var me = await userService.GetCurrentUserAsync();
            d.LockedByName = me.Success && !string.IsNullOrWhiteSpace(me.Data?.FullName) ? me.Data.FullName : user.UserName;
        }
        d.LockedBy = user.UserId;
        d.LockedAt = DateTimeOffset.UtcNow;
    }

    public static DashboardLockDto? LockOf(DynamicDashboard d, string? userId)
        => LockActive(d) ? new DashboardLockDto(d.LockedBy!, d.LockedByName ?? "", d.LockedAt!.Value, d.LockedAt!.Value + LockTtl, d.LockedBy == userId) : null;

    public static async Task<Dictionary<Guid, string>> LoadWidgetTypesAsync(IApplicationUnitOfWork uow, DashboardDraft draft, CancellationToken ct)
    {
        var ids = draft.Items.Where(i => i.WidgetId is not null).Select(i => i.WidgetId!.Value).Distinct().ToList();
        return await uow.Repository<Widget>().GetQueryable(x => ids.Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, x => x.WidgetType, ct);
    }

    public static async Task<DashboardSnapshot?> LoadPublishedSnapshotAsync(IApplicationUnitOfWork uow, DynamicDashboard d, CancellationToken ct)
    {
        if (d.PublishedVersion is not { } v)
            return null;
        var json = await uow.Repository<DashboardVersion>().GetQueryable(x => x.DashboardId == d.Id && x.Version == v)
            .Select(x => x.SnapshotJson).FirstOrDefaultAsync(ct);
        return json is null ? null : DashboardSnapshot.Parse(json);
    }

    public static async Task SyncRowsAsync(IApplicationUnitOfWork uow, Guid dashboardId, DashboardDraft draft, CancellationToken ct)
    {
        var itemRepo = uow.Repository<DashboardItem>();
        var existing = await itemRepo.GetQueryable(x => x.DashboardId == dashboardId, disableTracking: false).ToListAsync(ct);
        var keep = draft.Items.Select(i => i.Id).ToHashSet();
        var removed = existing.Where(x => !keep.Contains(x.Id)).ToList();
        if (removed.Count > 0)
            await itemRepo.DeleteRangeAsync(removed, ct);
        var byId = existing.ToDictionary(x => x.Id);
        var order = 0;
        foreach (var item in draft.Items)
        {
            var isNew = !byId.TryGetValue(item.Id, out var row);
            row ??= new DashboardItem { Id = item.Id, DashboardId = dashboardId };
            row.ParentItemId = item.ParentId;
            row.TabKey = item.TabKey;
            row.ItemType = item.Type;
            row.WidgetId = item.WidgetId;
            row.ElementType = item.ElementType;
            row.ConfigJson = item.Config is { ValueKind: JsonValueKind.Object } c ? c.GetRawText() : null;
            row.LayoutJson = JsonSerializer.Serialize(item.Layout, DashboardDraft.JsonOptions);
            row.VisibilityJson = item.Visibility is null ? null : JsonSerializer.Serialize(item.Visibility, DashboardDraft.JsonOptions);
            row.SortOrder = order++;
            if (isNew) await itemRepo.AddAsync(row, ct);
            else await itemRepo.UpdateAsync(row, ct);
        }

        var filterRepo = uow.Repository<DashboardFilter>();
        var existingFilters = await filterRepo.GetQueryable(x => x.DashboardId == dashboardId, disableTracking: false).ToListAsync(ct);
        var filterKeys = draft.Filters.Select(f => f.Key).ToHashSet();
        var removedFilters = existingFilters.Where(x => !filterKeys.Contains(x.Key)).ToList();
        if (removedFilters.Count > 0)
            await filterRepo.DeleteRangeAsync(removedFilters, ct);
        var byKey = existingFilters.Where(x => filterKeys.Contains(x.Key)).ToDictionary(x => x.Key);
        order = 0;
        foreach (var f in draft.Filters)
        {
            var isNew = !byKey.TryGetValue(f.Key, out var row);
            row ??= new DashboardFilter { Id = Guid.NewGuid(), DashboardId = dashboardId, Key = f.Key };
            row.Label = f.Label;
            row.FilterType = f.Type;
            row.OptionsSourceJson = f.OptionsSource is null ? null : JsonSerializer.Serialize(f.OptionsSource, DashboardDraft.JsonOptions);
            row.DefaultValueJson = f.Default is { } d && d.ValueKind != JsonValueKind.Null ? d.GetRawText() : null;
            row.DependsOn = f.DependsOn.ToArray();
            row.IsRequired = f.Required;
            row.Placement = f.Placement;
            row.MappingsJson = JsonSerializer.Serialize(f.Mappings, DashboardDraft.JsonOptions);
            row.SortOrder = order++;
            if (isNew) await filterRepo.AddAsync(row, ct);
            else await filterRepo.UpdateAsync(row, ct);
        }
    }

    public static async Task RewriteDependenciesAsync(IApplicationUnitOfWork uow, DynamicDashboard d, DashboardDraft draft,
        DashboardSnapshot? published, CancellationToken ct)
    {
        var repo = uow.Repository<DataDependency>();
        var old = await repo.GetQueryable(x => x.SourceType == DependencyTypes.Dashboard && x.SourceId == d.Id, disableTracking: false).ToListAsync(ct);
        if (old.Count > 0)
            await repo.DeleteRangeAsync(old, ct);

        var widgetIds = draft.Items.Where(i => i.WidgetId is not null).Select(i => i.WidgetId!.Value)
            .Concat(published?.Widgets.Keys ?? Enumerable.Empty<Guid>())
            .Distinct().ToList();
        var deps = widgetIds.Select(id => new DataDependency
        {
            Id = Guid.NewGuid(),
            SourceType = DependencyTypes.Dashboard,
            SourceId = d.Id,
            TargetType = DependencyTypes.Widget,
            TargetId = id,
        }).ToList();

        if (published is not null)
        {
            var fieldsByModel = new Dictionary<Guid, HashSet<string>>();
            foreach (var item in published.Draft.Items.Where(i => i.WidgetId is not null))
            {
                if (!published.Widgets.TryGetValue(item.WidgetId!.Value, out var w) || w.ModelId is not { } modelId)
                    continue;
                var set = fieldsByModel.TryGetValue(modelId, out var s) ? s : fieldsByModel[modelId] = [];
                if (w.Query is not null)
                    set.UnionWith(WidgetSlotRules.UsedFields(w.Query));
                foreach (var f in published.Draft.Filters)
                    foreach (var m in f.Mappings.Where(m => m.ItemId == item.Id && !m.Ignore && m.Field is not null))
                        set.Add(m.Field!);
            }
            deps.AddRange(fieldsByModel.Select(kv => new DataDependency
            {
                Id = Guid.NewGuid(),
                SourceType = DependencyTypes.Dashboard,
                SourceId = d.Id,
                TargetType = DependencyTypes.Model,
                TargetId = kv.Key,
                Fields = kv.Value.OrderBy(x => x).ToArray(),
            }));
        }
        if (deps.Count > 0)
            await repo.AddRangeAsync(deps, ct);
    }

    public static DashboardDraft CloneWithNewIds(DashboardDraft draft)
    {
        var map = draft.Items.ToDictionary(i => i.Id, _ => Guid.NewGuid());
        return draft with
        {
            Items = draft.Items.Select(i => i with
            {
                Id = map[i.Id],
                ParentId = i.ParentId is { } p && map.TryGetValue(p, out var np) ? np : null,
            }).ToList(),
            Filters = draft.Filters.Select(f => f with
            {
                Mappings = f.Mappings.Where(m => map.ContainsKey(m.ItemId)).Select(m => m with { ItemId = map[m.ItemId] }).ToList(),
            }).ToList(),
        };
    }

    public sealed record Usage(Dictionary<Guid, List<string>> Apps, Dictionary<Guid, List<string>> Departments);

    public static async Task<Usage> LoadUsageAsync(IApplicationUnitOfWork uow, List<Guid> dashboardIds, CancellationToken ct)
    {
        var rows = await (
            from n in uow.Repository<MenuNode>().GetQueryable(x => x.DashboardId != null && dashboardIds.Contains(x.DashboardId!.Value) && !x.IsDeleted)
            join a in uow.Repository<DashboardApp>().GetQueryable(x => !x.IsDeleted) on n.AppId equals a.Id
            select new { DashboardId = n.DashboardId!.Value, a.Name, a.DepartmentCodes })
            .ToListAsync(ct);
        return new Usage(
            rows.GroupBy(r => r.DashboardId).ToDictionary(g => g.Key, g => g.Select(r => r.Name).Distinct().ToList()),
            rows.GroupBy(r => r.DashboardId).ToDictionary(g => g.Key, g => g.SelectMany(r => r.DepartmentCodes).Distinct().ToList()));
    }

    public static DashboardListItemDto ToListItem(DynamicDashboard d, Usage usage, string? userId) => new()
    {
        Id = d.Id,
        Code = d.Code,
        Name = d.Name,
        Description = d.Description,
        Icon = d.Icon,
        AppId = d.AppId,
        Status = d.Status,
        PublishedVersion = d.PublishedVersion,
        HasUnpublishedChanges = d.HasUnpublishedChanges,
        IsTemplate = d.IsTemplate,
        ItemCount = DashboardDraft.Parse(d.DraftLayoutJson).Items.Count,
        UsedInApps = usage.Apps.GetValueOrDefault(d.Id) ?? [],
        Departments = usage.Departments.GetValueOrDefault(d.Id) ?? [],
        Lock = LockOf(d, userId),
        Created = d.Created,
        LastModified = d.LastModified,
    };

    public static async Task<DashboardDetailDto> ToDetailAsync(IApplicationUnitOfWork uow, DynamicDashboard d, string? userId, CancellationToken ct)
    {
        var draft = DashboardDraft.Parse(d.DraftLayoutJson);
        var item = ToListItem(d, await LoadUsageAsync(uow, [d.Id], ct), userId);
        var widgetIds = draft.Items.Where(i => i.WidgetId is not null).Select(i => i.WidgetId!.Value).Distinct().ToList();
        var widgets = await uow.Repository<Widget>().GetQueryable(x => widgetIds.Contains(x.Id))
            .Select(x => new DashboardWidgetRefDto(x.Id, x.Code, x.Name, x.WidgetType, x.Version, x.ModelId, x.Status, x.IsDeleted))
            .ToListAsync(ct);
        return new DashboardDetailDto
        {
            Id = item.Id,
            Code = item.Code,
            Name = item.Name,
            Description = item.Description,
            Icon = item.Icon,
            AppId = item.AppId,
            Status = item.Status,
            PublishedVersion = item.PublishedVersion,
            HasUnpublishedChanges = item.HasUnpublishedChanges,
            IsTemplate = item.IsTemplate,
            ItemCount = item.ItemCount,
            UsedInApps = item.UsedInApps,
            Departments = item.Departments,
            Lock = item.Lock,
            Created = item.Created,
            LastModified = item.LastModified,
            Draft = draft,
            Settings = ParseElement(d.SettingsJson),
            Widgets = widgets,
        };
    }

    public static JsonElement? ParseElement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,99}$")]
    private static partial Regex SlugPattern();
}
