using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DashboardStudio.Apps;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DashboardStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Viewer;

public sealed record ViewerDashboardDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Icon { get; init; }
    public string Status { get; init; } = null!;
    public int Version { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
    public DashboardDraft Draft { get; init; } = new();
    public Dictionary<Guid, SnapshotWidget> Widgets { get; init; } = [];
    public ViewerAppRefDto? App { get; init; }
    public List<string> Breadcrumb { get; init; } = [];
    public bool CanExport { get; init; }
    public List<Guid> AiCommentaryWidgetIds { get; init; } = [];
}

public sealed record ViewerAppRefDto(string Code, string Name);

public sealed record ExportFileDto(byte[] Content, string ContentType, string FileName, bool Truncated);

public sealed record GetViewerDashboardQuery(string Slug, string? App) : IRequest<BaseResult<ViewerDashboardDto>>;

public sealed record ViewerItemDataCommand : IRequest<BaseResult<TabularResult>>
{
    public string Slug { get; set; } = null!;
    public Guid ItemId { get; set; }
    public string? App { get; set; }
    public Dictionary<string, JsonElement>? Filters { get; init; }
    public int? Offset { get; init; }
    public int? Limit { get; init; }
    public List<QuerySort>? Sort { get; init; }
}

public sealed record ViewerFilterOptionsQuery : IRequest<BaseResult<List<FilterOptionDto>>>
{
    public string Slug { get; set; } = null!;
    public string Key { get; set; } = null!;
    public string? App { get; set; }
    public string? Search { get; init; }
    public Dictionary<string, JsonElement>? ParentValues { get; init; }
    public int PageSize { get; init; } = 50;
}

public sealed record ExportViewerItemCommand : IRequest<BaseResult<ExportFileDto>>
{
    public string Slug { get; set; } = null!;
    public Guid ItemId { get; set; }
    public string? App { get; set; }
    public string Format { get; set; } = "xlsx";
    public Dictionary<string, JsonElement>? Filters { get; init; }
    public List<QuerySort>? Sort { get; init; }
}

public sealed class GetViewerDashboardHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetViewerDashboardQuery, BaseResult<ViewerDashboardDto>>
{
    public async Task<BaseResult<ViewerDashboardDto>> Handle(GetViewerDashboardQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var access = await ViewerAccess.ResolveAsync(uow, scope, request.Slug, request.App, ct);
        if (!access.Success)
            return BaseResult<ViewerDashboardDto>.Failure(access.Errors);

        var ctx = access.Data;
        var d = ctx.Dashboard;
        var widgetIds = ctx.Draft.Items.Where(i => i.WidgetId is not null).Select(i => i.WidgetId!.Value).ToHashSet();
        var interactions = await uow.Repository<Widget>()
            .GetQueryable(x => widgetIds.Contains(x.Id) && !x.IsDeleted && x.Status == StudioStatuses.Published && x.InteractionsJson != null)
            .Select(x => new { x.Id, x.InteractionsJson })
            .ToListAsync(ct);
        return BaseResult<ViewerDashboardDto>.Ok(new ViewerDashboardDto
        {
            Id = d.Id,
            Code = d.Code,
            Name = d.Name,
            Description = d.Description,
            Icon = d.Icon,
            Status = d.Status,
            Version = ctx.Snapshot.Version,
            PublishedAt = ctx.Snapshot.PublishedAt,
            Draft = ctx.Draft,
            Widgets = ctx.Snapshot.Widgets.Where(w => widgetIds.Contains(w.Key)).ToDictionary(w => w.Key, w => w.Value),
            App = ctx.App is { } app ? new ViewerAppRefDto(app.Code, app.Name) : null,
            Breadcrumb = ctx.Breadcrumb,
            CanExport = ctx.CanExport,
            AiCommentaryWidgetIds = interactions
                .Where(w => AiCommentaryConfig.FromInteractions(w.InteractionsJson) is { Enabled: true })
                .Select(w => w.Id).ToList(),
        });
    }
}

public sealed class ViewerItemDataHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser,
    IModelQueryService queryService) : IRequestHandler<ViewerItemDataCommand, BaseResult<TabularResult>>
{
    public async Task<BaseResult<TabularResult>> Handle(ViewerItemDataCommand request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var access = await ViewerAccess.ResolveAsync(uow, scope, request.Slug, request.App, ct);
        if (!access.Success)
            return BaseResult<TabularResult>.Failure(access.Errors);
        if (ViewerAccess.WidgetOf(access.Data, request.ItemId) is not { } target)
            return BaseResult<TabularResult>.Failure(ViewerAccess.ItemDenied());

        return await DashboardItemData.ExecuteAsync(queryService, target.ModelId, target.Spec, request.ItemId, access.Data.Draft.Filters,
            request.Filters, request.Offset, request.Limit, request.Sort, ViewerAccess.DataScopeOf(scope), ct,
            pivot: target.Widget.WidgetType == WidgetTypes.Pivot);
    }
}

public sealed class ViewerFilterOptionsHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser,
    IMediator mediator) : IRequestHandler<ViewerFilterOptionsQuery, BaseResult<List<FilterOptionDto>>>
{
    public async Task<BaseResult<List<FilterOptionDto>>> Handle(ViewerFilterOptionsQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var access = await ViewerAccess.ResolveAsync(uow, scope, request.Slug, request.App, ct);
        if (!access.Success)
            return BaseResult<List<FilterOptionDto>>.Failure(access.Errors);
        return await DashboardItemData.FilterOptionsAsync(mediator, access.Data.Draft.Filters, request.Key, request.Search,
            request.ParentValues, request.PageSize, useDraft: false, ViewerAccess.DataScopeOf(scope), ct);
    }
}

public sealed class ExportViewerItemHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser,
    IModelQueryService queryService) : IRequestHandler<ExportViewerItemCommand, BaseResult<ExportFileDto>>
{
    public async Task<BaseResult<ExportFileDto>> Handle(ExportViewerItemCommand request, CancellationToken ct)
    {
        var format = request.Format?.ToLowerInvariant();
        if (format is not ("xlsx" or "csv"))
            return BaseResult<ExportFileDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Định dạng xuất chỉ nhận xlsx hoặc csv.", "format"));

        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var access = await ViewerAccess.ResolveAsync(uow, scope, request.Slug, request.App, ct);
        if (!access.Success)
            return BaseResult<ExportFileDto>.Failure(access.Errors);
        if (!access.Data.CanExport)
            return BaseResult<ExportFileDto>.Failure(new Error(ErrorCode.NoPermission, "Bạn không có quyền xuất dữ liệu trên trang này."));
        if (ViewerAccess.WidgetOf(access.Data, request.ItemId) is not { } target)
            return BaseResult<ExportFileDto>.Failure(ViewerAccess.ItemDenied());
        if (!ViewerAccess.ExportFormats(target.Widget).Contains(format))
            return BaseResult<ExportFileDto>.Failure(new Error(ErrorCode.NoPermission, $"Widget không cho phép xuất {format.ToUpperInvariant()}."));

        var data = await DashboardItemData.ExecuteAsync(queryService, target.ModelId, target.Spec, request.ItemId, access.Data.Draft.Filters,
            request.Filters, offset: 0, limit: null, request.Sort, ViewerAccess.DataScopeOf(scope), ct, forExport: true,
            pivot: target.Widget.WidgetType == WidgetTypes.Pivot);
        if (!data.Success)
            return BaseResult<ExportFileDto>.Failure(data.Errors);

        var title = ViewerAccess.TitleOf(access.Data.Draft.Items.First(i => i.Id == request.ItemId), target.Widget);
        var fileName = TabularExport.FileName(access.Data.Dashboard.Code, title, format, DateTimeOffset.UtcNow);
        var file = format == "xlsx"
            ? new ExportFileDto(TabularExport.ToXlsx(data.Data, title), TabularExport.XlsxContentType, fileName, data.Data.Meta.Truncated)
            : new ExportFileDto(TabularExport.ToCsv(data.Data), TabularExport.CsvContentType, fileName, data.Data.Meta.Truncated);
        return BaseResult<ExportFileDto>.Ok(file);
    }
}

internal sealed record ViewerContext(
    DynamicDashboard Dashboard,
    DashboardSnapshot Snapshot,
    DashboardDraft Draft,
    DashboardApp? App,
    List<string> Breadcrumb,
    bool CanExport);

internal sealed record ViewerWidgetTarget(SnapshotWidget Widget, Guid ModelId, QuerySpec Spec);

internal static class ViewerAccess
{
    internal sealed record PagePermission(bool CanView, bool CanExport);

    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy dashboard hoặc dashboard chưa được xuất bản.");

    public static Error Denied() => new(ErrorCode.NoPermission, "Bạn không có quyền xem dashboard này.");

    public static Error ItemDenied() => new(ErrorCode.NoPermission, "Bạn không có quyền xem dữ liệu của mục này.");

    public static async Task<BaseResult<ViewerContext>> ResolveAsync(IApplicationUnitOfWork uow, ViewerScope scope, string slug, string? appCode,
        CancellationToken ct)
    {
        var dashboard = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Code == slug && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (dashboard is null || dashboard.PublishedVersion is null
            || dashboard.Status is not (StudioStatuses.Published or StudioStatuses.Hidden))
            return BaseResult<ViewerContext>.Failure(NotFound());
        if (dashboard.Status == StudioStatuses.Hidden && !scope.IsTenantAdmin)
            return BaseResult<ViewerContext>.Failure(new Error(ErrorCode.DashboardHidden, "Dashboard đang tạm ẩn, vui lòng quay lại sau."));

        var page = await FindPageAsync(uow, scope, dashboard.Id, appCode, ct);
        if (page is null && !scope.IsTenantAdmin)
            return BaseResult<ViewerContext>.Failure(Denied());

        var snapshot = await DashboardRules.LoadPublishedSnapshotAsync(uow, dashboard, ct);
        if (snapshot is null)
            return BaseResult<ViewerContext>.Failure(NotFound());

        var allowExport = !(snapshot.Draft.Settings is { ValueKind: JsonValueKind.Object } settings
            && settings.TryGetProperty("allowExport", out var allow) && allow.ValueKind == JsonValueKind.False);
        return BaseResult<ViewerContext>.Ok(new ViewerContext(
            dashboard,
            snapshot,
            ViewerVisibility.FilterForViewer(snapshot.Draft, scope, DateTimeOffset.UtcNow),
            page?.App,
            page?.Breadcrumb ?? [dashboard.Name],
            allowExport && (page?.Permission.CanExport ?? scope.IsTenantAdmin)));
    }

    private sealed record Page(DashboardApp App, List<string> Breadcrumb, PagePermission Permission);

    private static async Task<Page?> FindPageAsync(IApplicationUnitOfWork uow, ViewerScope scope, Guid dashboardId, string? appCode, CancellationToken ct)
    {
        var apps = await AppRules.AccessibleAppsAsync(uow, scope, ct);
        if (!string.IsNullOrWhiteSpace(appCode))
            apps = apps.Where(a => a.Code == appCode).ToList();
        var appIds = apps.Select(a => a.Id).ToList();

        var appsWithPage = await uow.Repository<MenuNode>()
            .GetQueryable(x => x.DashboardId == dashboardId && appIds.Contains(x.AppId) && !x.IsDeleted)
            .Select(x => x.AppId).Distinct().ToListAsync(ct);
        if (appsWithPage.Count == 0)
            return null;

        var nodes = await uow.Repository<MenuNode>().GetQueryable(x => appsWithPage.Contains(x.AppId) && !x.IsDeleted).ToListAsync(ct);
        var byId = nodes.ToDictionary(n => n.Id);
        var permissions = await PagePermissionsAsync(uow, scope, appsWithPage, ct);

        foreach (var app in apps.Where(a => appsWithPage.Contains(a.Id)))
        {
            foreach (var node in nodes.Where(n => n.AppId == app.Id && n.DashboardId == dashboardId).OrderBy(n => n.Level).ThenBy(n => n.SortOrder))
            {
                var path = new List<MenuNode>();
                for (MenuNode? cur = node; cur is not null; cur = cur.ParentId is { } p ? byId.GetValueOrDefault(p) : null)
                    path.Insert(0, cur);
                if (path.Any(n => !n.IsVisible))
                    continue;

                var permission = scope.IsTenantAdmin ? new PagePermission(true, true) : permissions(app.Id, node.Id);
                if (!permission.CanView)
                    continue;
                return new Page(app, [app.Name, .. path.Select(n => n.Title)], permission);
            }
        }
        return null;
    }

    private static async Task<Func<Guid, Guid, PagePermission>> PagePermissionsAsync(IApplicationUnitOfWork uow, ViewerScope scope,
        List<Guid> appIds, CancellationToken ct)
    {
        var userId = scope.UserId?.ToString() ?? "";
        var subTenant = scope.SubTenantId?.ToString() ?? "";
        var departments = scope.DepartmentCodes.ToList();
        var roles = scope.SystemRoles.ToList();
        var myRoles = await (
                from m in uow.Repository<AppRoleMember>().GetQueryable(x => !x.IsDeleted)
                join r in uow.Repository<AppRole>().GetQueryable(x => appIds.Contains(x.AppId) && !x.IsDeleted) on m.RoleId equals r.Id
                where (m.SubjectType == "user" && m.SubjectValue == userId)
                      || (m.SubjectType == "department" && departments.Contains(m.SubjectValue))
                      || (m.SubjectType == "system_role" && roles.Contains(m.SubjectValue))
                      || (m.SubjectType == "sub_tenant" && m.SubjectValue == subTenant)
                select new { r.Id, r.AppId })
            .Distinct()
            .ToListAsync(ct);
        var roleIds = myRoles.Select(r => r.Id).ToList();
        var perms = await uow.Repository<AppRolePagePerm>().GetQueryable(x => roleIds.Contains(x.RoleId) && !x.IsDeleted).ToListAsync(ct);

        return (appId, nodeId) =>
        {
            var inApp = myRoles.Where(r => r.AppId == appId).Select(r => r.Id).ToList();
            if (inApp.Count == 0)
                return new PagePermission(true, true);
            var effective = inApp.Select(roleId =>
                perms.FirstOrDefault(p => p.RoleId == roleId && p.MenuNodeId == nodeId)
                ?? perms.FirstOrDefault(p => p.RoleId == roleId && p.MenuNodeId is null)).ToList();
            if (effective.Any(p => p is null))
                return new PagePermission(true, true);
            return new PagePermission(effective.Any(p => p!.CanView), effective.Any(p => p!.CanView && p.CanExport));
        };
    }

    public static ViewerWidgetTarget? WidgetOf(ViewerContext ctx, Guid itemId)
    {
        var item = ctx.Draft.Items.FirstOrDefault(i => i.Id == itemId);
        if (item?.WidgetId is not { } widgetId || !ctx.Snapshot.Widgets.TryGetValue(widgetId, out var widget)
            || widget.ModelId is not { } modelId || widget.Query is not { } spec)
            return null;
        return new ViewerWidgetTarget(widget, modelId, spec);
    }

    public static ViewerDataScope DataScopeOf(ViewerScope scope) => scope.IsTenantAdmin
        ? ViewerDataScope.Unrestricted
        : new ViewerDataScope
        {
            SubTenantId = scope.SubTenantId?.ToString(),
            DepartmentCodes = scope.DepartmentCodes,
            HidePii = true,
            IsAdmin = false,
        };

    public static IReadOnlySet<string> ExportFormats(SnapshotWidget widget)
    {
        if (widget.Interactions is { ValueKind: JsonValueKind.Object } i && i.TryGetProperty("export", out var export)
            && export.ValueKind == JsonValueKind.Array)
            return export.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToHashSet();
        return new HashSet<string> { "xlsx", "csv" };
    }

    public static string TitleOf(DashboardDraftItem item, SnapshotWidget widget)
    {
        if (item.Config is { ValueKind: JsonValueKind.Object } c && c.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(t.GetString()))
            return t.GetString()!;
        if (widget.Visual is { ValueKind: JsonValueKind.Object } v && v.TryGetProperty("title", out var vt) && vt.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(vt.GetString()))
            return vt.GetString()!;
        return widget.Name;
    }
}

public static class ViewerAccessScopes
{
    public static ViewerDataScope DataScopeOf(ViewerScope scope) => ViewerAccess.DataScopeOf(scope);
}

public static class ViewerVisibility
{
    public static DashboardDraft FilterForViewer(DashboardDraft draft, ViewerScope scope, DateTimeOffset now)
    {
        var myRoles = scope.SystemRoles.Select(NormalizeRole).ToHashSet();
        bool Allowed(DashboardDraftItem item)
        {
            if (item.Visibility is not { } v)
                return true;
            if (v.Hidden || (v.From is { } from && now < from) || (v.To is { } to && now > to))
                return false;
            if (scope.IsTenantAdmin)
                return true;
            if (v.Departments.Count > 0 && !v.Departments.Any(d => scope.DepartmentCodes.Contains(d, StringComparer.OrdinalIgnoreCase)))
                return false;
            return v.Roles.Count == 0 || v.Roles.Any(r => myRoles.Contains(NormalizeRole(r)));
        }

        var kept = draft.Items.Where(Allowed).ToDictionary(i => i.Id);
        bool changed;
        do
        {
            changed = false;
            foreach (var item in kept.Values.Where(i => i.ParentId is { } p && !kept.ContainsKey(p)).ToList())
                changed |= kept.Remove(item.Id);
        } while (changed);

        var items = draft.Items.Where(i => kept.ContainsKey(i.Id)).ToList();
        var filters = draft.Filters
            .Select(f => f with { Mappings = f.Mappings.Where(m => kept.ContainsKey(m.ItemId)).ToList() })
            .ToList();
        return draft with { Items = items, Filters = filters };
    }

    private static string NormalizeRole(string role) => role.Replace("_", "").Replace("-", "").ToLowerInvariant();
}
