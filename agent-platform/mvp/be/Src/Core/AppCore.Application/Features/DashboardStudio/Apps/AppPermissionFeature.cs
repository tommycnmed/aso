using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Apps;

public sealed record AppRoleMemberDto
{
    public string SubjectType { get; init; } = null!;
    public string SubjectValue { get; init; } = null!;
    public string? Label { get; init; }
}

public sealed record AppRoleDto
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public bool IsSystem { get; init; }
    public List<AppRoleMemberDto> Members { get; init; } = [];
}

public sealed record PagePermDto
{
    public string RoleCode { get; init; } = null!;
    public bool CanView { get; init; } = true;
    public bool CanExport { get; init; } = true;
}

public sealed record AppPagePermsDto
{
    public Guid? MenuNodeId { get; init; }
    public string? Title { get; init; }
    public string? NodeType { get; init; }
    public Guid? DashboardId { get; init; }
    public string? DashboardStatus { get; init; }
    public List<PagePermDto> Perms { get; init; } = [];
}

public sealed record AppPermissionsDto
{
    public Guid AppId { get; init; }
    public string AccessMode { get; init; } = null!;
    public string[] DepartmentCodes { get; init; } = [];
    public List<AppRoleDto> Roles { get; init; } = [];
    public List<AppPagePermsDto> Pages { get; init; } = [];
    public List<string> Warnings { get; init; } = [];
}

public sealed record GetAppPermissionsQuery(Guid AppId) : IRequest<BaseResult<AppPermissionsDto>>;

public sealed record SaveAppPermissionsCommand : IRequest<BaseResult<AppPermissionsDto>>
{
    public Guid AppId { get; set; }
    public List<AppRoleDto> Roles { get; init; } = [];
    public List<AppPagePermsDto> Pages { get; init; } = [];
}

public sealed class GetAppPermissionsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAppPermissionsQuery, BaseResult<AppPermissionsDto>>
{
    public async Task<BaseResult<AppPermissionsDto>> Handle(GetAppPermissionsQuery request, CancellationToken ct)
    {
        var app = await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == request.AppId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        return app is null
            ? BaseResult<AppPermissionsDto>.Failure(AppRules.NotFound())
            : BaseResult<AppPermissionsDto>.Ok(await AppPermissionRules.LoadAsync(uow, app, ct));
    }
}

public sealed class SaveAppPermissionsHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<SaveAppPermissionsCommand, BaseResult<AppPermissionsDto>>
{
    public async Task<BaseResult<AppPermissionsDto>> Handle(SaveAppPermissionsCommand request, CancellationToken ct)
    {
        var app = await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == request.AppId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (app is null)
            return BaseResult<AppPermissionsDto>.Failure(AppRules.NotFound());

        var nodeIds = await uow.Repository<MenuNode>()
            .GetQueryable(x => x.AppId == app.Id && x.NodeType != MenuNodeTypes.Group && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync(ct);
        if (AppPermissionRules.Validate(request, nodeIds.ToHashSet()) is { } error)
            return BaseResult<AppPermissionsDto>.Failure(error);

        var roleRepo = uow.Repository<AppRole>();
        var memberRepo = uow.Repository<AppRoleMember>();
        var permRepo = uow.Repository<AppRolePagePerm>();
        var existing = await roleRepo.GetQueryable(x => x.AppId == app.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var existingIds = existing.Select(r => r.Id).ToList();

        var byCode = existing.ToDictionary(r => r.Code);
        var sent = request.Roles.ToDictionary(r => r.Code.Trim());
        var actor = user.UserName ?? user.UserId;
        foreach (var role in existing.Where(r => !r.IsSystem && !sent.ContainsKey(r.Code)))
            await roleRepo.SoftDeleteAsync(role, actor, ct);

        var order = AppRules.SystemRoles.Length;
        foreach (var (code, dto) in sent)
        {
            if (byCode.TryGetValue(code, out var role))
            {
                if (!role.IsSystem && role.Name != dto.Name.Trim())
                {
                    role.Name = dto.Name.Trim();
                    await roleRepo.UpdateAsync(role, ct);
                }
                continue;
            }
            role = new AppRole { Id = Guid.NewGuid(), AppId = app.Id, Code = code, Name = dto.Name.Trim(), IsSystem = false, SortOrder = order++ };
            await roleRepo.AddAsync(role, ct);
            byCode[code] = role;
        }

        var oldMembers = await memberRepo.GetQueryable(x => existingIds.Contains(x.RoleId), disableTracking: false).ToListAsync(ct);
        if (oldMembers.Count > 0)
            await memberRepo.DeleteRangeAsync(oldMembers, ct);
        var oldPerms = await permRepo.GetQueryable(x => existingIds.Contains(x.RoleId), disableTracking: false).ToListAsync(ct);
        if (oldPerms.Count > 0)
            await permRepo.DeleteRangeAsync(oldPerms, ct);

        var members = sent
            .SelectMany(r => r.Value.Members.Select(m => new AppRoleMember
            {
                Id = Guid.NewGuid(),
                RoleId = byCode[r.Key].Id,
                SubjectType = m.SubjectType,
                SubjectValue = AppPermissionRules.NormalizeSubject(m.SubjectType, m.SubjectValue),
            }))
            .DistinctBy(m => (m.RoleId, m.SubjectType, m.SubjectValue))
            .ToList();
        if (members.Count > 0)
            await memberRepo.AddRangeAsync(members, ct);

        var perms = request.Pages
            .SelectMany(p => p.Perms.Where(x => sent.ContainsKey(x.RoleCode)).Select(x => new AppRolePagePerm
            {
                Id = Guid.NewGuid(),
                RoleId = byCode[x.RoleCode].Id,
                MenuNodeId = p.MenuNodeId,
                CanView = x.CanView,
                CanExport = x.CanView && x.CanExport,
            }))
            .DistinctBy(p => (p.RoleId, p.MenuNodeId))
            .ToList();
        if (perms.Count > 0)
            await permRepo.AddRangeAsync(perms, ct);

        await uow.SaveChangesAsync();
        return BaseResult<AppPermissionsDto>.Ok(await AppPermissionRules.LoadAsync(uow, app, ct));
    }
}

internal static partial class AppPermissionRules
{
    public static readonly IReadOnlySet<string> SubjectTypes = new HashSet<string> { "user", "department", "system_role", "sub_tenant" };

    private static readonly Dictionary<string, string> SystemRoleLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        [SystemRoleTypes.Tenant.Admin] = "Quản trị tenant",
        [SystemRoleTypes.Tenant.User] = "Người dùng",
    };

    public static string NormalizeSubject(string type, string value) => type switch
    {
        "department" => DepartmentEnums.Normalize(value) ?? value.Trim(),
        "user" or "sub_tenant" => Guid.TryParse(value, out var id) ? id.ToString() : value.Trim(),
        _ => value.Trim(),
    };

    public static Error? Validate(SaveAppPermissionsCommand request, IReadOnlySet<Guid> pageIds)
    {
        Error Invalid(string message, string field) => new(ErrorCode.FieldDataInvalid, message, field);

        var codes = new HashSet<string>();
        foreach (var role in request.Roles)
        {
            var code = role.Code?.Trim() ?? "";
            if (!RoleCodePattern().IsMatch(code))
                return Invalid($"Mã vai trò '{role.Code}' gồm chữ thường, số, gạch dưới (tối đa 50 ký tự).", "roles");
            if (!codes.Add(code))
                return Invalid($"Mã vai trò '{code}' bị trùng.", "roles");
            if (string.IsNullOrWhiteSpace(role.Name) || role.Name.Length > 200)
                return Invalid("Tên vai trò bắt buộc, tối đa 200 ký tự.", "roles");
            if (role.Members.Count > 500)
                return Invalid($"Vai trò '{role.Name}' tối đa 500 thành viên.", "roles");
            foreach (var member in role.Members)
            {
                if (!SubjectTypes.Contains(member.SubjectType ?? ""))
                    return Invalid($"Loại thành viên '{member.SubjectType}' không hợp lệ.", "roles");
                if (string.IsNullOrWhiteSpace(member.SubjectValue))
                    return Invalid("Thành viên thiếu giá trị.", "roles");
                if (member.SubjectType == "department" && !DepartmentEnums.IsValid(member.SubjectValue))
                    return Invalid($"Phòng ban '{member.SubjectValue}' không hợp lệ.", "roles");
                if (member.SubjectType is "user" or "sub_tenant" && !Guid.TryParse(member.SubjectValue, out _))
                    return Invalid($"Id '{member.SubjectValue}' không hợp lệ.", "roles");
            }
        }
        foreach (var (code, _) in AppRules.SystemRoles)
            if (!codes.Contains(code))
                return Invalid($"Không xoá được vai trò hệ thống '{code}'.", "roles");
        if (codes.Count > 50)
            return Invalid("Tối đa 50 vai trò mỗi ứng dụng.", "roles");

        foreach (var page in request.Pages)
        {
            if (page.MenuNodeId is { } id && !pageIds.Contains(id))
                return Invalid("Có quyền gán cho page không thuộc menu của ứng dụng.", "pages");
            if (page.Perms.FirstOrDefault(p => !codes.Contains(p.RoleCode ?? "")) is { } unknown)
                return Invalid($"Vai trò '{unknown.RoleCode}' không tồn tại.", "pages");
        }
        return null;
    }

    public static async Task<AppPermissionsDto> LoadAsync(IApplicationUnitOfWork uow, DashboardApp app, CancellationToken ct)
    {
        var roles = await uow.Repository<AppRole>().GetQueryable(x => x.AppId == app.Id && !x.IsDeleted)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(ct);
        var roleIds = roles.Select(r => r.Id).ToList();
        var members = await uow.Repository<AppRoleMember>().GetQueryable(x => roleIds.Contains(x.RoleId) && !x.IsDeleted).ToListAsync(ct);
        var perms = await uow.Repository<AppRolePagePerm>().GetQueryable(x => roleIds.Contains(x.RoleId) && !x.IsDeleted).ToListAsync(ct);
        var nodes = await MenuTree.LoadAsync(uow, app.Id, ct);
        var targets = await MenuTree.LoadTargetsAsync(uow, nodes, ct);
        var labels = await SubjectLabelsAsync(uow, members, ct);
        var codeOf = roles.ToDictionary(r => r.Id, r => r.Code);

        List<PagePermDto> PermsOf(Guid? nodeId) => perms.Where(p => p.MenuNodeId == nodeId)
            .Select(p => new PagePermDto { RoleCode = codeOf[p.RoleId], CanView = p.CanView, CanExport = p.CanExport }).ToList();

        var pages = new List<AppPagePermsDto> { new() { MenuNodeId = null, Title = "Mặc định cho page mới", Perms = PermsOf(null) } };
        pages.AddRange(MenuTree.Flat(nodes).Where(n => n.NodeType != MenuNodeTypes.Group).Select(n => new AppPagePermsDto
        {
            MenuNodeId = n.Id,
            Title = n.Title,
            NodeType = n.NodeType,
            DashboardId = n.DashboardId,
            DashboardStatus = n.DashboardId is { } d ? targets.Dashboards.GetValueOrDefault(d)?.Status : null,
            Perms = PermsOf(n.Id),
        }));

        var dto = new AppPermissionsDto
        {
            AppId = app.Id,
            AccessMode = app.AccessMode,
            DepartmentCodes = app.DepartmentCodes,
            Roles = roles.Select(r => new AppRoleDto
            {
                Code = r.Code,
                Name = r.Name,
                IsSystem = r.IsSystem,
                Members = members.Where(m => m.RoleId == r.Id).Select(m => new AppRoleMemberDto
                {
                    SubjectType = m.SubjectType,
                    SubjectValue = m.SubjectValue,
                    Label = labels.GetValueOrDefault((m.SubjectType, m.SubjectValue)),
                }).ToList(),
            }).ToList(),
            Pages = pages,
        };
        return dto with { Warnings = await WarningsAsync(uow, app, dto, nodes, ct) };
    }

    private static async Task<List<string>> WarningsAsync(IApplicationUnitOfWork uow, DashboardApp app, AppPermissionsDto dto,
        List<MenuNode> nodes, CancellationToken ct)
    {
        var warnings = new List<string>();
        if (app.DepartmentCodes.Length == 0 && app.AccessMode == AppAccessModes.Sharing)
            warnings.Add("Ứng dụng chưa gán phòng ban: chỉ thành viên vai trò và quản trị tenant mở được.");
        if (app.AccessMode == AppAccessModes.RolesOnly)
        {
            if (dto.Roles.All(r => r.Members.Count == 0))
                warnings.Add("Ứng dụng chỉ cho thành viên vai trò nhưng chưa vai trò nào có thành viên — hãy thêm người xem vào vai trò 'Người xem'.");
            var defaults = dto.Pages[0].Perms;
            foreach (var page in dto.Pages.Skip(1))
            {
                var effective = dto.Roles.Where(r => r.Members.Count > 0)
                    .Select(r => page.Perms.FirstOrDefault(p => p.RoleCode == r.Code) ?? defaults.FirstOrDefault(p => p.RoleCode == r.Code))
                    .ToList();
                if (effective.Count > 0 && effective.All(p => p is { CanView: false }))
                    warnings.Add($"Page '{page.Title}' chưa vai trò nào có thành viên được xem.");
            }
        }
        foreach (var page in dto.Pages.Where(p => p.DashboardId is not null && p.DashboardStatus is not StudioStatuses.Published))
            warnings.Add($"Dashboard của page '{page.Title}' chưa xuất bản — người xem chưa thấy page này.");

        if (app.DepartmentCodes.Length == 0)
            return warnings;
        var dashboardIds = nodes.Where(n => n.DashboardId is not null).Select(n => n.DashboardId!.Value).Distinct().ToList();
        var modelIds = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.SourceType == DependencyTypes.Dashboard && dashboardIds.Contains(x.SourceId) && x.TargetType == DependencyTypes.Model && !x.IsDeleted)
            .Select(x => x.TargetId).Distinct().ToListAsync(ct);
        var datasetsByModel = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.SourceType == DependencyTypes.Model && modelIds.Contains(x.SourceId) && x.TargetType == DependencyTypes.Dataset && !x.IsDeleted)
            .Select(x => new { x.SourceId, x.TargetId }).ToListAsync(ct);
        var datasetIds = datasetsByModel.Select(x => x.TargetId).Distinct().ToList();
        var assigned = (await uow.Repository<DatasetDepartmentAssignment>()
                .GetQueryable(x => datasetIds.Contains(x.DatasetId) && !x.IsDeleted)
                .Select(x => new { x.DatasetId, x.DepartmentCode }).ToListAsync(ct))
            .ToLookup(x => x.DatasetId, x => x.DepartmentCode);
        var datasetNames = await uow.Repository<DataDataset>().GetQueryable(x => datasetIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var modelNames = await uow.Repository<DataModel>().GetQueryable(x => modelIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

        foreach (var link in datasetsByModel)
        {
            var missing = app.DepartmentCodes.Where(d => !assigned[link.TargetId].Contains(d)).ToList();
            if (missing.Count == 0)
                continue;
            warnings.Add($"Model '{modelNames.GetValueOrDefault(link.SourceId)}' dùng dataset '{datasetNames.GetValueOrDefault(link.TargetId)}' " +
                         $"chưa gán cho phòng ban {string.Join(", ", missing.Select(d => DepartmentEnums.GetLabel(d) ?? d))}.");
        }
        return warnings;
    }

    private static async Task<Dictionary<(string, string), string>> SubjectLabelsAsync(IApplicationUnitOfWork uow, List<AppRoleMember> members,
        CancellationToken ct)
    {
        var labels = new Dictionary<(string, string), string>();
        var userIds = members.Where(m => m.SubjectType == "user").Select(m => Guid.TryParse(m.SubjectValue, out var id) ? id : Guid.Empty).ToList();
        var subTenantIds = members.Where(m => m.SubjectType == "sub_tenant").Select(m => Guid.TryParse(m.SubjectValue, out var id) ? id : Guid.Empty).ToList();
        foreach (var u in await uow.Repository<User>().GetQueryable(x => userIds.Contains(x.Id)).Select(x => new { x.Id, x.FullName, x.Email }).ToListAsync(ct))
            labels[("user", u.Id.ToString())] = string.IsNullOrWhiteSpace(u.FullName) ? u.Email : u.FullName;
        foreach (var s in await uow.Repository<SubTenant>().GetQueryable(x => subTenantIds.Contains(x.Id)).Select(x => new { x.Id, x.Name }).ToListAsync(ct))
            labels[("sub_tenant", s.Id.ToString())] = s.Name;
        foreach (var m in members)
        {
            if (m.SubjectType == "department")
                labels[(m.SubjectType, m.SubjectValue)] = DepartmentEnums.GetLabel(m.SubjectValue) ?? m.SubjectValue;
            else if (m.SubjectType == "system_role")
                labels[(m.SubjectType, m.SubjectValue)] = SystemRoleLabels.GetValueOrDefault(m.SubjectValue) ?? m.SubjectValue;
        }
        return labels;
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,49}$")]
    private static partial Regex RoleCodePattern();
}
