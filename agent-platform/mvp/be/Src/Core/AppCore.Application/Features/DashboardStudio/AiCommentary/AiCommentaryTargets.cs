using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Interfaces;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record CommentaryTarget(Guid? SubTenantId, string DepartmentCode);

public sealed class AiCommentaryTargetIndex
{
    private readonly Dictionary<Guid, HashSet<CommentaryTarget>> _byWidget;

    private AiCommentaryTargetIndex(Dictionary<Guid, HashSet<CommentaryTarget>> byWidget) => _byWidget = byWidget;

    public static async Task<AiCommentaryTargetIndex> BuildAsync(IApplicationUnitOfWork uow, CancellationToken ct)
    {
        var dashboards = await uow.Repository<DynamicDashboard>()
            .GetQueryable(x => !x.IsDeleted && x.Status == StudioStatuses.Published && x.PublishedVersion != null)
            .ToListAsync(ct);
        var widgetsByDashboard = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var dashboard in dashboards)
        {
            if (await DashboardRules.LoadPublishedSnapshotAsync(uow, dashboard, ct) is { } snapshot)
                widgetsByDashboard[dashboard.Id] = snapshot.Widgets.Keys.ToHashSet();
        }

        var dashboardIds = widgetsByDashboard.Keys.ToList();
        var pages = await uow.Repository<MenuNode>()
            .GetQueryable(x => !x.IsDeleted && x.DashboardId != null && dashboardIds.Contains(x.DashboardId.Value))
            .Select(x => new { x.AppId, DashboardId = x.DashboardId!.Value })
            .ToListAsync(ct);
        var appIds = pages.Select(p => p.AppId).Distinct().ToList();
        var apps = await uow.Repository<DashboardApp>()
            .GetQueryable(x => !x.IsDeleted && appIds.Contains(x.Id) && x.Status != StudioStatuses.Archived)
            .ToListAsync(ct);
        var roleDepartments = await (
                from m in uow.Repository<AppRoleMember>().GetQueryable(x => !x.IsDeleted && x.SubjectType == "department")
                join r in uow.Repository<AppRole>().GetQueryable(x => !x.IsDeleted && appIds.Contains(x.AppId)) on m.RoleId equals r.Id
                select new { r.AppId, m.SubjectValue })
            .ToListAsync(ct);

        var departmentsByApp = apps.ToDictionary(
            a => a.Id,
            a => (a.SubTenantId, Departments: a.DepartmentCodes
                .Concat(roleDepartments.Where(r => r.AppId == a.Id).Select(r => r.SubjectValue))
                .Select(DepartmentEnums.Normalize).OfType<string>().ToHashSet()));

        var byWidget = new Dictionary<Guid, HashSet<CommentaryTarget>>();
        foreach (var page in pages)
        {
            if (!departmentsByApp.TryGetValue(page.AppId, out var app))
                continue;
            foreach (var widgetId in widgetsByDashboard[page.DashboardId])
            {
                var set = byWidget.TryGetValue(widgetId, out var s) ? s : byWidget[widgetId] = [];
                foreach (var department in app.Departments)
                    set.Add(new CommentaryTarget(app.SubTenantId, department));
            }
        }
        return new AiCommentaryTargetIndex(byWidget);
    }

    public List<CommentaryTarget> For(Widget widget, AiCommentaryConfig config)
    {
        if (config.Departments is { Count: > 0 } explicitDepartments)
            return explicitDepartments.Select(DepartmentEnums.Normalize).OfType<string>().Distinct()
                .Select(d => new CommentaryTarget(widget.SubTenantId, d)).ToList();
        if (!_byWidget.TryGetValue(widget.Id, out var targets))
            return [];
        return targets.Select(t => widget.SubTenantId is { } sub ? t with { SubTenantId = sub } : t)
            .Distinct().OrderBy(t => t.DepartmentCode, StringComparer.Ordinal).ToList();
    }
}

public static class AiCommentaryModelFields
{
    public static async Task<Dictionary<string, SlotFieldInfo>> LoadAsync(IApplicationUnitOfWork uow, Guid modelId, CancellationToken ct)
    {
        var version = await uow.Repository<DataModel>().GetQueryable(x => x.Id == modelId && !x.IsDeleted)
            .Select(x => x.PublishedVersion).FirstOrDefaultAsync(ct);
        if (version is null)
            return [];
        return await uow.Repository<DataModelField>()
            .GetQueryable(x => x.ModelId == modelId && x.Version == version && !x.IsHidden)
            .Select(x => new SlotFieldInfo(x.Key, x.DataType, x.Role, x.DefaultAgg))
            .ToDictionaryAsync(x => x.Key, ct);
    }
}
