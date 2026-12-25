using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.Forms;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Apps;

public sealed record AppDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Icon { get; init; }
    public string? Description { get; init; }
    public string[] DepartmentCodes { get; init; } = [];
    public JsonElement? Appearance { get; init; }
    public string AccessMode { get; init; } = null!;
    public string Status { get; init; } = null!;
    public int SortOrder { get; init; }
    public int PageCount { get; init; }
    public DateTimeOffset Created { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record MenuNodeDto
{
    public Guid? Id { get; init; }
    public string NodeType { get; init; } = null!;
    public string Title { get; init; } = null!;
    public string? Icon { get; init; }
    public Guid? DashboardId { get; init; }
    public Guid? FormId { get; init; }
    public string? Url { get; init; }
    public bool IsVisible { get; init; } = true;
    public string? TargetCode { get; init; }
    public List<MenuNodeDto> Children { get; init; } = [];
}

public sealed record MyAppGroupDto(string DepartmentCode, string DepartmentName, List<AppDto> Apps);

public sealed record GetAppsQuery : IRequest<BaseResult<List<AppDto>>>
{
    public string? Search { get; init; }
    public string? DepartmentCode { get; init; }
    public string? Status { get; init; }
}

public sealed record GetAppQuery(Guid Id) : IRequest<BaseResult<AppDto>>;

public record AppBody
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Icon { get; init; }
    public string? Description { get; init; }
    public string[] DepartmentCodes { get; init; } = [];
    public JsonElement? Appearance { get; init; }
    public string? AccessMode { get; init; }
    public string? Status { get; init; }
    public int SortOrder { get; init; }
}

public sealed record CreateAppCommand : AppBody, IRequest<BaseResult<AppDto>>;

public sealed record UpdateAppCommand : AppBody, IRequest<BaseResult<AppDto>>
{
    public Guid Id { get; set; }
}

public sealed record DeleteAppCommand(Guid Id) : IRequest<BaseResult>;

public sealed record GetAppMenuQuery(Guid AppId) : IRequest<BaseResult<List<MenuNodeDto>>>;

public sealed record SaveAppMenuCommand : IRequest<BaseResult<List<MenuNodeDto>>>
{
    public Guid AppId { get; set; }
    public List<MenuNodeDto> Nodes { get; init; } = [];
}

public sealed record GetMyAppsQuery : IRequest<BaseResult<List<MyAppGroupDto>>>;

public sealed record GetMyAppMenuQuery(string Code) : IRequest<BaseResult<List<MenuNodeDto>>>;

public sealed class GetAppsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAppsQuery, BaseResult<List<AppDto>>>
{
    public async Task<BaseResult<List<AppDto>>> Handle(GetAppsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<DashboardApp>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }
        if (DepartmentEnums.Normalize(request.DepartmentCode) is { } dept)
            query = query.Where(x => x.DepartmentCodes.Contains(dept));
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);

        var apps = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(ct);
        return BaseResult<List<AppDto>>.Ok(await AppMapper.ToDtosAsync(uow, apps, ct));
    }
}

public sealed class GetAppHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAppQuery, BaseResult<AppDto>>
{
    public async Task<BaseResult<AppDto>> Handle(GetAppQuery request, CancellationToken ct)
    {
        var app = await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        return app is null
            ? BaseResult<AppDto>.Failure(AppRules.NotFound())
            : BaseResult<AppDto>.Ok((await AppMapper.ToDtosAsync(uow, [app], ct))[0]);
    }
}

public sealed class CreateAppHandler(IApplicationUnitOfWork uow) : IRequestHandler<CreateAppCommand, BaseResult<AppDto>>
{
    public async Task<BaseResult<AppDto>> Handle(CreateAppCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DashboardApp>();
        var code = request.Code?.Trim() ?? "";
        if (await repo.GetQueryable(x => x.Code == code && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<AppDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã ứng dụng '{code}' đã tồn tại.", "code"));

        var app = new DashboardApp { Id = Guid.NewGuid() };
        if (AppRules.Apply(app, request) is { } error)
            return BaseResult<AppDto>.Failure(error);
        await repo.AddAsync(app, ct);

        await uow.Repository<AppRole>().AddRangeAsync(AppRules.SystemRoles.Select((r, i) => new AppRole
        {
            Id = Guid.NewGuid(),
            AppId = app.Id,
            Code = r.Code,
            Name = r.Name,
            IsSystem = true,
            SortOrder = i,
        }).ToList(), ct);
        await uow.SaveChangesAsync();
        return BaseResult<AppDto>.Ok((await AppMapper.ToDtosAsync(uow, [app], ct))[0]);
    }
}

public sealed class UpdateAppHandler(IApplicationUnitOfWork uow) : IRequestHandler<UpdateAppCommand, BaseResult<AppDto>>
{
    public async Task<BaseResult<AppDto>> Handle(UpdateAppCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DashboardApp>();
        var app = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (app is null)
            return BaseResult<AppDto>.Failure(AppRules.NotFound());

        var code = request.Code?.Trim() ?? "";
        if (code != app.Code && await repo.GetQueryable(x => x.Code == code && x.Id != app.Id && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<AppDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã ứng dụng '{code}' đã tồn tại.", "code"));
        if (AppRules.Apply(app, request) is { } error)
            return BaseResult<AppDto>.Failure(error);

        await repo.UpdateAsync(app, ct);
        await uow.SaveChangesAsync();
        return BaseResult<AppDto>.Ok((await AppMapper.ToDtosAsync(uow, [app], ct))[0]);
    }
}

public sealed class DeleteAppHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user) : IRequestHandler<DeleteAppCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteAppCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DashboardApp>();
        var app = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (app is null)
            return BaseResult.Failure(AppRules.NotFound());

        var menuRepo = uow.Repository<MenuNode>();
        var nodes = await menuRepo.GetQueryable(x => x.AppId == app.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        if (nodes.Count > 0)
            await menuRepo.DeleteRangeAsync(nodes, ct);
        await repo.SoftDeleteAsync(app, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class GetAppMenuHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAppMenuQuery, BaseResult<List<MenuNodeDto>>>
{
    public async Task<BaseResult<List<MenuNodeDto>>> Handle(GetAppMenuQuery request, CancellationToken ct)
    {
        if (!await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == request.AppId && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<List<MenuNodeDto>>.Failure(AppRules.NotFound());
        var nodes = await MenuTree.LoadAsync(uow, request.AppId, ct);
        var targets = await MenuTree.LoadTargetsAsync(uow, nodes, ct);
        return BaseResult<List<MenuNodeDto>>.Ok(MenuTree.Build(nodes, targets, _ => true));
    }
}

public sealed class SaveAppMenuHandler(IApplicationUnitOfWork uow) : IRequestHandler<SaveAppMenuCommand, BaseResult<List<MenuNodeDto>>>
{
    public async Task<BaseResult<List<MenuNodeDto>>> Handle(SaveAppMenuCommand request, CancellationToken ct)
    {
        if (!await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == request.AppId && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<List<MenuNodeDto>>.Failure(AppRules.NotFound());

        var flat = new List<(MenuNodeDto Node, Guid Id, Guid? ParentId, short Level, int Order)>();
        var issues = new List<string>();
        MenuTree.Flatten(request.Nodes, null, 1, flat, issues);
        if (issues.Count == 0)
            issues.AddRange(await MenuTree.CheckTargetsAsync(uow, flat.Select(f => f.Node).ToList(), ct));
        if (issues.Count > 0)
            return BaseResult<List<MenuNodeDto>>.Failure(new Error(ErrorCode.FieldDataInvalid, string.Join(" ", issues.Distinct().Take(10)), "nodes"));

        var repo = uow.Repository<MenuNode>();
        var existing = await repo.GetQueryable(x => x.AppId == request.AppId && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var byId = existing.ToDictionary(x => x.Id);
        var keep = flat.Select(f => f.Id).ToHashSet();

        var removed = existing.Where(x => !keep.Contains(x.Id)).ToList();
        if (removed.Count > 0)
            await repo.DeleteRangeAsync(removed, ct);

        foreach (var (node, id, parentId, level, order) in flat)
        {
            var isNew = !byId.TryGetValue(id, out var entity);
            entity ??= new MenuNode { Id = id, AppId = request.AppId };
            entity.ParentId = parentId;
            entity.Level = level;
            entity.NodeType = node.NodeType;
            entity.Title = node.Title.Trim();
            entity.Icon = node.Icon;
            entity.DashboardId = node.NodeType == MenuNodeTypes.Dashboard ? node.DashboardId : null;
            entity.FormId = node.NodeType == MenuNodeTypes.Form ? node.FormId : null;
            entity.Url = node.NodeType == MenuNodeTypes.Link ? node.Url?.Trim() : null;
            entity.IsVisible = node.IsVisible;
            entity.SortOrder = order;
            if (isNew)
                await repo.AddAsync(entity, ct);
            else
                await repo.UpdateAsync(entity, ct);
        }
        await uow.SaveChangesAsync();

        var nodes = await MenuTree.LoadAsync(uow, request.AppId, ct);
        return BaseResult<List<MenuNodeDto>>.Ok(MenuTree.Build(nodes, await MenuTree.LoadTargetsAsync(uow, nodes, ct), _ => true));
    }
}

public sealed class GetMyAppsHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetMyAppsQuery, BaseResult<List<MyAppGroupDto>>>
{
    public async Task<BaseResult<List<MyAppGroupDto>>> Handle(GetMyAppsQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var apps = await AppRules.AccessibleAppsAsync(uow, scope, ct);
        var dtos = (await AppMapper.ToDtosAsync(uow, apps, ct)).ToDictionary(a => a.Id);

        var groups = new List<MyAppGroupDto>();
        foreach (var code in DepartmentEnums.Codes)
        {
            if (!scope.IsTenantAdmin && !scope.DepartmentCodes.Contains(code))
                continue;
            var inGroup = apps.Where(a => a.DepartmentCodes.Contains(code)).Select(a => dtos[a.Id]).ToList();
            if (inGroup.Count > 0)
                groups.Add(new MyAppGroupDto(code, DepartmentEnums.GetLabel(code) ?? code, inGroup));
        }
        var ungrouped = apps.Where(a => !groups.Any(g => g.Apps.Any(x => x.Id == a.Id))).Select(a => dtos[a.Id]).ToList();
        if (ungrouped.Count > 0)
            groups.Add(new MyAppGroupDto("", "Khác", ungrouped));
        return BaseResult<List<MyAppGroupDto>>.Ok(groups);
    }
}

public sealed class GetMyAppMenuHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetMyAppMenuQuery, BaseResult<List<MenuNodeDto>>>
{
    public async Task<BaseResult<List<MenuNodeDto>>> Handle(GetMyAppMenuQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var app = (await AppRules.AccessibleAppsAsync(uow, scope, ct)).FirstOrDefault(a => a.Code == request.Code);
        if (app is null)
            return BaseResult<List<MenuNodeDto>>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy ứng dụng hoặc bạn không có quyền truy cập."));

        var nodes = (await MenuTree.LoadAsync(uow, app.Id, ct)).Where(n => n.IsVisible).ToList();
        var targets = await MenuTree.LoadTargetsAsync(uow, nodes, ct);
        return BaseResult<List<MenuNodeDto>>.Ok(MenuTree.Build(nodes, targets, n => n.NodeType switch
        {
            MenuNodeTypes.Dashboard => n.DashboardId is { } d && targets.Dashboards.TryGetValue(d, out var t) && t.Status == StudioStatuses.Published,
            MenuNodeTypes.Form => n.FormId is { } f && targets.Forms.TryGetValue(f, out var t) && t.Status == "published",
            _ => true,
        }, pruneEmptyGroups: true));
    }
}

internal static partial class AppRules
{
    public static readonly (string Code, string Name)[] SystemRoles =
    [
        ("owner", "Chủ sở hữu"),
        ("admin", "Quản trị"),
        ("editor", "Biên tập"),
        ("viewer", "Người xem"),
    ];

    private static readonly IReadOnlySet<string> NavLayouts = new HashSet<string> { "side", "top" };

    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy ứng dụng.");

    public static Error? Apply(DashboardApp app, AppBody body)
    {
        var code = body.Code?.Trim() ?? "";
        if (!CodePattern().IsMatch(code))
            return new Error(ErrorCode.FieldDataInvalid, "Mã ứng dụng gồm chữ thường, số, gạch ngang/gạch dưới, bắt đầu bằng chữ (tối đa 100 ký tự).", "code");
        if (string.IsNullOrWhiteSpace(body.Name) || body.Name.Length > 200)
            return new Error(ErrorCode.FieldDataInvalid, "Tên ứng dụng bắt buộc, tối đa 200 ký tự.", "name");

        var departments = new List<string>();
        foreach (var dept in body.DepartmentCodes ?? [])
        {
            if (DepartmentEnums.Normalize(dept) is not { } normalized)
                return new Error(ErrorCode.FieldDataInvalid, $"Phòng ban '{dept}' không hợp lệ.", "departmentCodes");
            departments.Add(normalized);
        }

        var accessMode = body.AccessMode ?? AppAccessModes.Sharing;
        if (!AppAccessModes.All.Contains(accessMode))
            return new Error(ErrorCode.FieldDataInvalid, $"Chế độ truy cập '{accessMode}' không hợp lệ.", "accessMode");
        var status = body.Status ?? app.Status;
        if (!StudioStatuses.All.Contains(status))
            return new Error(ErrorCode.FieldDataInvalid, $"Trạng thái '{status}' không hợp lệ.", "status");

        string? appearance = null;
        if (body.Appearance is { ValueKind: JsonValueKind.Object } a)
        {
            if (a.TryGetProperty("navLayout", out var nav) && (nav.ValueKind != JsonValueKind.String || !NavLayouts.Contains(nav.GetString()!)))
                return new Error(ErrorCode.FieldDataInvalid, "navLayout chỉ nhận 'side' hoặc 'top'.", "appearance");
            appearance = a.GetRawText();
        }

        app.Code = code;
        app.Name = body.Name.Trim();
        app.Icon = body.Icon;
        app.Description = body.Description;
        app.DepartmentCodes = departments.Distinct().ToArray();
        app.AppearanceJson = appearance;
        app.AccessMode = accessMode;
        app.Status = status;
        app.SortOrder = body.SortOrder;
        return null;
    }

    public static async Task<List<DashboardApp>> AccessibleAppsAsync(IApplicationUnitOfWork uow, ViewerScope scope, CancellationToken ct)
    {
        var apps = await uow.Repository<DashboardApp>()
            .GetQueryable(x => x.Status == StudioStatuses.Published && !x.IsDeleted)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .ToListAsync(ct);
        if (scope.IsTenantAdmin)
            return apps;

        var appIds = apps.Select(a => a.Id).ToList();
        var userId = scope.UserId?.ToString() ?? "";
        var departments = scope.DepartmentCodes.ToList();
        var roles = scope.SystemRoles.ToList();
        var subTenant = scope.SubTenantId?.ToString() ?? "";
        var memberOf = await (
                from m in uow.Repository<AppRoleMember>().GetQueryable(x => !x.IsDeleted)
                join r in uow.Repository<AppRole>().GetQueryable(x => appIds.Contains(x.AppId) && !x.IsDeleted) on m.RoleId equals r.Id
                where (m.SubjectType == "user" && m.SubjectValue == userId)
                      || (m.SubjectType == "department" && departments.Contains(m.SubjectValue))
                      || (m.SubjectType == "system_role" && roles.Contains(m.SubjectValue))
                      || (m.SubjectType == "sub_tenant" && m.SubjectValue == subTenant)
                select r.AppId)
            .Distinct()
            .ToListAsync(ct);

        return apps.Where(a => memberOf.Contains(a.Id)
                || (a.AccessMode == AppAccessModes.Sharing && a.DepartmentCodes.Any(d => scope.DepartmentCodes.Contains(d))))
            .ToList();
    }

    [GeneratedRegex("^[a-z][a-z0-9_-]{0,99}$")]
    private static partial Regex CodePattern();
}

internal static class MenuTree
{
    public const int MaxPages = 100;
    public const int MaxGroups = 100;

    public sealed record Target(string Code, string Status);

    public sealed record Targets(Dictionary<Guid, Target> Dashboards, Dictionary<Guid, Target> Forms);

    public static Task<List<MenuNode>> LoadAsync(IApplicationUnitOfWork uow, Guid appId, CancellationToken ct)
        => uow.Repository<MenuNode>().GetQueryable(x => x.AppId == appId && !x.IsDeleted)
            .OrderBy(x => x.Level).ThenBy(x => x.SortOrder)
            .ToListAsync(ct);

    public static async Task<Targets> LoadTargetsAsync(IApplicationUnitOfWork uow, IReadOnlyCollection<MenuNode> nodes, CancellationToken ct)
    {
        var dashboardIds = nodes.Where(n => n.DashboardId is not null).Select(n => n.DashboardId!.Value).Distinct().ToList();
        var formIds = nodes.Where(n => n.FormId is not null).Select(n => n.FormId!.Value).Distinct().ToList();
        var dashboards = await uow.Repository<DynamicDashboard>()
            .GetQueryable(x => dashboardIds.Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, x => new Target(x.Code, x.Status), ct);
        var forms = await uow.Repository<DynamicForm>()
            .GetQueryable(x => formIds.Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, x => new Target(x.Code, x.Status), ct);
        return new Targets(dashboards, forms);
    }

    public static IEnumerable<MenuNode> Flat(IReadOnlyCollection<MenuNode> nodes)
    {
        var children = nodes.ToLookup(n => n.ParentId);
        IEnumerable<MenuNode> Walk(Guid? parentId) => children[parentId].OrderBy(n => n.SortOrder).SelectMany(n => Walk(n.Id).Prepend(n));
        return Walk(null);
    }

    public static List<MenuNodeDto> Build(IReadOnlyCollection<MenuNode> nodes, Targets targets, Func<MenuNode, bool> include,
        bool pruneEmptyGroups = false)
    {
        var children = nodes.ToLookup(n => n.ParentId);

        List<MenuNodeDto> BuildLevel(Guid? parentId) => children[parentId]
            .OrderBy(n => n.SortOrder)
            .Select(n =>
            {
                if (n.NodeType != MenuNodeTypes.Group && !include(n))
                    return null;
                var kids = n.NodeType == MenuNodeTypes.Group ? BuildLevel(n.Id) : [];
                if (n.NodeType == MenuNodeTypes.Group && pruneEmptyGroups && kids.Count == 0)
                    return null;
                return new MenuNodeDto
                {
                    Id = n.Id,
                    NodeType = n.NodeType,
                    Title = n.Title,
                    Icon = n.Icon,
                    DashboardId = n.DashboardId,
                    FormId = n.FormId,
                    Url = n.Url,
                    IsVisible = n.IsVisible,
                    TargetCode = n.DashboardId is { } d ? targets.Dashboards.GetValueOrDefault(d)?.Code
                        : n.FormId is { } f ? targets.Forms.GetValueOrDefault(f)?.Code : null,
                    Children = kids,
                };
            })
            .OfType<MenuNodeDto>()
            .ToList();

        return BuildLevel(null);
    }

    public static void Flatten(List<MenuNodeDto> nodes, Guid? parentId, short level,
        List<(MenuNodeDto Node, Guid Id, Guid? ParentId, short Level, int Order)> flat, List<string> issues)
    {
        var order = 0;
        foreach (var node in nodes)
        {
            var title = string.IsNullOrWhiteSpace(node.Title) ? "(không tên)" : node.Title.Trim();
            if (level > MenuNodeTypes.MaxLevel)
            {
                issues.Add($"Menu tối đa {MenuNodeTypes.MaxLevel} cấp ('{title}').");
                continue;
            }
            if (!MenuNodeTypes.All.Contains(node.NodeType ?? ""))
                issues.Add($"Loại node '{node.NodeType}' không hợp lệ.");
            if (string.IsNullOrWhiteSpace(node.Title) || node.Title.Length > 200)
                issues.Add("Tiêu đề menu bắt buộc, tối đa 200 ký tự.");
            if (node.NodeType == MenuNodeTypes.Group && level == MenuNodeTypes.MaxLevel)
                issues.Add($"Nhóm '{title}' không được ở cấp {MenuNodeTypes.MaxLevel}.");
            if (node.NodeType != MenuNodeTypes.Group && node.Children.Count > 0)
                issues.Add($"Chỉ nhóm mới có menu con ('{title}').");
            switch (node.NodeType)
            {
                case MenuNodeTypes.Dashboard when node.DashboardId is null:
                    issues.Add($"Chọn dashboard cho '{title}'.");
                    break;
                case MenuNodeTypes.Form when node.FormId is null:
                    issues.Add($"Chọn form cho '{title}'.");
                    break;
                case MenuNodeTypes.Link when !IsSafeUrl(node.Url):
                    issues.Add($"Liên kết của '{title}' phải là https:// hoặc đường dẫn nội bộ bắt đầu bằng '/'.");
                    break;
            }

            var id = node.Id is { } existing && existing != Guid.Empty && flat.All(f => f.Id != existing) ? existing : Guid.NewGuid();
            flat.Add((node, id, parentId, level, order++));
            if (node.NodeType == MenuNodeTypes.Group)
                Flatten(node.Children, id, (short)(level + 1), flat, issues);
        }

        if (parentId is null)
        {
            if (flat.Count(f => f.Node.NodeType == MenuNodeTypes.Group) > MaxGroups)
                issues.Add($"Tối đa {MaxGroups} nhóm mỗi ứng dụng.");
            if (flat.Count(f => f.Node.NodeType != MenuNodeTypes.Group) > MaxPages)
                issues.Add($"Tối đa {MaxPages} page mỗi ứng dụng.");
        }
    }

    public static async Task<List<string>> CheckTargetsAsync(IApplicationUnitOfWork uow, List<MenuNodeDto> nodes, CancellationToken ct)
    {
        var dashboardIds = nodes.Where(n => n.NodeType == MenuNodeTypes.Dashboard && n.DashboardId is not null).Select(n => n.DashboardId!.Value).Distinct().ToList();
        var formIds = nodes.Where(n => n.NodeType == MenuNodeTypes.Form && n.FormId is not null).Select(n => n.FormId!.Value).Distinct().ToList();
        var foundDashboards = await uow.Repository<DynamicDashboard>().GetQueryable(x => dashboardIds.Contains(x.Id) && !x.IsDeleted).Select(x => x.Id).ToListAsync(ct);
        var foundForms = await uow.Repository<DynamicForm>().GetQueryable(x => formIds.Contains(x.Id) && !x.IsDeleted).Select(x => x.Id).ToListAsync(ct);
        var issues = new List<string>();
        if (dashboardIds.Except(foundDashboards).Any())
            issues.Add("Có menu trỏ tới dashboard không tồn tại.");
        if (formIds.Except(foundForms).Any())
            issues.Add("Có menu trỏ tới form không tồn tại.");
        return issues;
    }

    private static bool IsSafeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;
        url = url.Trim();
        if (url.StartsWith('/') && !url.StartsWith("//"))
            return true;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    }
}

internal static class AppMapper
{
    public static async Task<List<AppDto>> ToDtosAsync(IApplicationUnitOfWork uow, IReadOnlyCollection<DashboardApp> apps, CancellationToken ct)
    {
        var ids = apps.Select(a => a.Id).ToList();
        var pages = await uow.Repository<MenuNode>()
            .GetQueryable(x => ids.Contains(x.AppId) && x.NodeType != MenuNodeTypes.Group && !x.IsDeleted)
            .GroupBy(x => x.AppId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return apps.Select(a => new AppDto
        {
            Id = a.Id,
            Code = a.Code,
            Name = a.Name,
            Icon = a.Icon,
            Description = a.Description,
            DepartmentCodes = a.DepartmentCodes,
            Appearance = ParseElement(a.AppearanceJson),
            AccessMode = a.AccessMode,
            Status = a.Status,
            SortOrder = a.SortOrder,
            PageCount = pages.GetValueOrDefault(a.Id),
            Created = a.Created,
            LastModified = a.LastModified,
        }).ToList();
    }

    private static JsonElement? ParseElement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
