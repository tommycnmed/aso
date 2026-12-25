using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Masters;
using AppCore.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Organization;

public static class OrgUnitTypes
{
    public const string Tenant = "tenant";
    public const string SubTenant = "sub_tenant";
    public const string Department = "department";
}

public record OrgTreeItemDto
{
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Type { get; set; } = null!;
    public string? SubTenantId { get; set; }
    public int UserCount { get; set; }
    public List<OrgTreeItemDto> Children { get; set; } = new();
}

public record GetOrgTreeQuery : IRequest<BaseResult<OrgTreeItemDto>>;

public class GetOrgTreeHandler(
    IMasterUnitOfWork masterUow,
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetOrgTreeQuery, BaseResult<OrgTreeItemDto>>
{
    public async Task<BaseResult<OrgTreeItemDto>> Handle(GetOrgTreeQuery request, CancellationToken ct)
    {
        var tenant = await OrgTreeHelper.LoadCurrentTenantAsync(masterUow, tenantContext, ct);
        if (tenant is null)
            return BaseResult<OrgTreeItemDto>.Failure(new Error(ErrorCode.TenantNotFound, "Không tìm thấy tenant"));

        var isTenantAdmin = (await authenticatedUser.GetUserRoles())
            .Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);

        var me = await OrgTreeHelper.ResolveCurrentUserAsync(userService);
        if (!isTenantAdmin && OrgTreeHelper.IsRole(me?.Role, TenantLocalRoleTypes.DepartmentManager))
        {
            var departmentCode = DepartmentEnums.Normalize(me!.DepartmentCode);
            if (departmentCode is null)
                return BaseResult<OrgTreeItemDto>.Failure(
                    new Error(ErrorCode.AccessDenied, "Bạn chưa được gán phòng ban."));

            var departmentUsers = await uow.Repository<User>()
                .GetAllAsync(x => !x.IsDeleted && x.IsActive && x.DepartmentCode == departmentCode, ct);

            return BaseResult<OrgTreeItemDto>.Ok(
                OrgTreeHelper.DepartmentNode(me.SubTenantId?.ToString(), departmentCode, departmentUsers.Count));
        }

        var users = await uow.Repository<User>().GetAllAsync(x => !x.IsDeleted && x.IsActive, ct);

        if (!isTenantAdmin)
        {
            if (me?.SubTenantId is not { } ownSubTenantId)
                return BaseResult<OrgTreeItemDto>.Failure(
                    new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem cây tổ chức."));

            var subTenant = await uow.Repository<SubTenant>().GetByIdAsync(ownSubTenantId, ct);
            if (subTenant is null || subTenant.IsDeleted)
                return BaseResult<OrgTreeItemDto>.Failure(
                    new Error(ErrorCode.NotFound, "Không tìm thấy công ty con của bạn"));

            var ownSubTenantKey = subTenant.Id.ToString();
            var ownUsers = users.Where(u => u.SubTenantId == subTenant.Id).ToList();

            var ownNode = new OrgTreeItemDto
            {
                Id = ownSubTenantKey,
                Name = subTenant.Name,
                Code = subTenant.Code,
                Type = OrgUnitTypes.SubTenant,
                SubTenantId = ownSubTenantKey,
                UserCount = ownUsers.Count,
            };
            ownNode.Children.AddRange(OrgTreeHelper.DepartmentNodes(ownSubTenantKey, ownUsers));
            return BaseResult<OrgTreeItemDto>.Ok(ownNode);
        }

        var subTenants = await uow.Repository<SubTenant>().GetAllAsync(x => !x.IsDeleted, ct);

        var root = new OrgTreeItemDto
        {
            Id = tenant.Id.ToString(),
            Name = tenant.Name,
            Code = tenant.Code,
            Type = OrgUnitTypes.Tenant,
            UserCount = users.Count,
        };

        root.Children.AddRange(OrgTreeHelper.DepartmentNodes(null, users));

        foreach (var subTenantItem in subTenants.OrderBy(x => x.Name))
        {
            var subTenantId = subTenantItem.Id.ToString();
            var node = new OrgTreeItemDto
            {
                Id = subTenantId,
                Name = subTenantItem.Name,
                Code = subTenantItem.Code,
                Type = OrgUnitTypes.SubTenant,
                SubTenantId = subTenantId,
                UserCount = users.Count(u => u.SubTenantId == subTenantItem.Id),
            };
            node.Children.AddRange(OrgTreeHelper.DepartmentNodes(subTenantId, users));
            root.Children.Add(node);
        }

        return BaseResult<OrgTreeItemDto>.Ok(root);
    }
}

public record TenantProfileDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Plan { get; set; } = null!;
    public DateTimeOffset? PlanExpiresAt { get; set; }
    public string Status { get; set; } = null!;
    public string DefaultCurrency { get; set; } = null!;
    public string Timezone { get; set; } = null!;
    public string? ShortName { get; set; }
    public string? TaxCode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset Created { get; set; }
}

public record GetTenantProfileQuery : IRequest<BaseResult<TenantProfileDto>>;

public class GetTenantProfileHandler(IMasterUnitOfWork masterUow, ITenantContext tenantContext)
    : IRequestHandler<GetTenantProfileQuery, BaseResult<TenantProfileDto>>
{
    public async Task<BaseResult<TenantProfileDto>> Handle(GetTenantProfileQuery request, CancellationToken ct)
    {
        var tenant = await OrgTreeHelper.LoadCurrentTenantAsync(masterUow, tenantContext, ct);
        if (tenant is null)
            return BaseResult<TenantProfileDto>.Failure(new Error(ErrorCode.TenantNotFound, "Không tìm thấy tenant"));

        return BaseResult<TenantProfileDto>.Ok(ToProfile(tenant));
    }

    internal static TenantProfileDto ToProfile(Tenant tenant) => new()
    {
        Id = tenant.Id,
        Name = tenant.Name,
        Code = tenant.Code,
        Plan = tenant.Plan,
        PlanExpiresAt = tenant.PlanExpiresAt,
        Status = tenant.Status,
        DefaultCurrency = tenant.DefaultCurrency,
        Timezone = tenant.Timezone,
        ShortName = tenant.ShortName,
        TaxCode = tenant.TaxCode,
        ContactEmail = tenant.ContactEmail,
        ContactPhone = tenant.ContactPhone,
        Website = tenant.Website,
        Address = tenant.Address,
        LogoUrl = tenant.LogoUrl,
        Description = tenant.Description,
        Created = tenant.Created,
    };
}

public record UpdateTenantProfileCommand : IRequest<BaseResult<bool>>
{
    public string Name { get; set; } = null!;
    public string? ShortName { get; set; }
    public string? TaxCode { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
    public string? Timezone { get; set; }
    public string? DefaultCurrency { get; set; }
}

public class UpdateTenantProfileHandler(
    IMasterUnitOfWork masterUow,
    ITenantContext tenantContext,
    IAuditLogService audit)
    : IRequestHandler<UpdateTenantProfileCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(UpdateTenantProfileCommand request, CancellationToken ct)
    {
        var tenant = await OrgTreeHelper.LoadCurrentTenantAsync(masterUow, tenantContext, ct);
        if (tenant is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.TenantNotFound, "Không tìm thấy tenant"));

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Tên tổ chức là bắt buộc"));

        var contactEmail = Clean(request.ContactEmail);
        if (contactEmail is not null && !System.Net.Mail.MailAddress.TryCreate(contactEmail, out _))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Email liên hệ không hợp lệ", nameof(request.ContactEmail)));

        var timezone = Clean(request.Timezone);
        var currency = Clean(request.DefaultCurrency)?.ToUpperInvariant();
        if (currency is not null && currency.Length != 3)
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Tiền tệ phải là mã 3 ký tự (ví dụ VND)", nameof(request.DefaultCurrency)));

        tenant.Name = name;
        tenant.ShortName = Clean(request.ShortName);
        tenant.TaxCode = Clean(request.TaxCode);
        tenant.ContactEmail = contactEmail;
        tenant.ContactPhone = Clean(request.ContactPhone);
        tenant.Website = Clean(request.Website);
        tenant.Address = Clean(request.Address);
        tenant.LogoUrl = Clean(request.LogoUrl);
        tenant.Description = Clean(request.Description);
        if (timezone is not null) tenant.Timezone = timezone;
        if (currency is not null) tenant.DefaultCurrency = currency;

        var repo = masterUow.Repository<Tenant>();
        await repo.UpdateAsync(tenant, ct);
        await masterUow.SaveChangesAsync();

        await audit.WriteAsync(
            "tenant.profile_updated",
            "tenants",
            tenant.Id.ToString(),
            "tenant",
            tenant.Id.ToString(),
            input: new Dictionary<string, object?>
            {
                ["name"] = tenant.Name,
                ["shortName"] = tenant.ShortName,
                ["taxCode"] = tenant.TaxCode,
                ["contactEmail"] = tenant.ContactEmail,
                ["contactPhone"] = tenant.ContactPhone,
                ["website"] = tenant.Website,
                ["address"] = tenant.Address,
                ["logoUrl"] = tenant.LogoUrl,
                ["description"] = tenant.Description,
                ["timezone"] = tenant.Timezone,
                ["defaultCurrency"] = tenant.DefaultCurrency,
            });

        return BaseResult<bool>.Ok(true);
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}

internal static class OrgTreeHelper
{
    internal static async Task<Tenant?> LoadCurrentTenantAsync(
        IMasterUnitOfWork masterUow,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        if (!Guid.TryParse(tenantContext.TenantId, out var tenantId))
            return null;

        var tenant = await masterUow.Repository<Tenant>().GetByIdAsync(tenantId, ct);
        return tenant is null || tenant.IsDeleted ? null : tenant;
    }

    internal static async Task<User?> ResolveCurrentUserAsync(IUserService userService)
    {
        var result = await userService.GetCurrentUserAsync();
        return result.Success ? result.Data : null;
    }

    internal static bool IsRole(string? role, string expected)
        => string.Equals(role, expected, StringComparison.OrdinalIgnoreCase);

    internal static IEnumerable<OrgTreeItemDto> DepartmentNodes(string? subTenantId, IReadOnlyList<User> users)
    {
        foreach (var code in DepartmentEnums.Codes)
        {
            var count = users.Count(u =>
                string.Equals(u.DepartmentCode, code, StringComparison.OrdinalIgnoreCase)
                && (subTenantId is null
                    || string.Equals(u.SubTenantId?.ToString(), subTenantId, StringComparison.OrdinalIgnoreCase)));

            yield return DepartmentNode(subTenantId, code, count);
        }
    }

    internal static OrgTreeItemDto DepartmentNode(string? subTenantId, string departmentCode, int userCount) => new()
    {
        Id = departmentCode,
        Name = DepartmentEnums.GetLabel(departmentCode) ?? departmentCode,
        Code = departmentCode,
        Type = OrgUnitTypes.Department,
        SubTenantId = subTenantId,
        UserCount = userCount,
    };
}
