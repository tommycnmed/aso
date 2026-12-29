using AppCore.Application.Features.Users;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class UsersEndpoints : EndpointGroupBase
{
    public override string GroupName => "users";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(GetUsers, "");
        builder.MapGet(GetMe, "me");
        builder.MapGet(GetById, "{id:guid}");
        builder.MapPost(Create, "");
        builder.MapPut(Update, "{id:guid}");
        builder.MapGet(GetRoles, "{id:guid}/roles");
        builder.MapPost(UpdateRoles, "{id:guid}/roles");
        builder.MapDelete(Delete, "{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<PagedResponse<object>> GetUsers(
        IUserService userService,
        IAuthenticatedUserService currentUser,
        int pageNumber = 1,
        int pageSize = 20,
        string? search = null,
        string? departmentCode = null,
        Guid? subTenantId = null,
        CancellationToken ct = default)
    {
        var scope = await ResolveManageScopeAsync(userService, currentUser);

        return scope.Kind switch
        {
            ManageScopeKind.TenantAdmin =>
                await userService.GetUsers(pageNumber, pageSize, search, departmentCode, subTenantId),
            ManageScopeKind.SubTenantAdmin =>
                await userService.GetUsers(pageNumber, pageSize, search, departmentCode, scope.SubTenantId),
            ManageScopeKind.DepartmentManager =>
                await userService.GetUsers(pageNumber, pageSize, search, scope.DepartmentCode, scope.SubTenantId),
            _ => PagedResponse<object>.Failure(
                new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem danh sách người dùng.")),
        };
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<CurrentTenantUserDto>> GetMe(IUserService userService, CancellationToken ct = default)
    {
        var result = await userService.ResolveCurrentUserProfileAsync();
        if (!result.Success || result.Data is null)
            return BaseResult<CurrentTenantUserDto>.Failure(
                result.Errors?.FirstOrDefault() ?? new Error(ErrorCode.UserNotFound, "Không tìm thấy hồ sơ người dùng trong tenant hiện tại."));

        var user = result.Data.User;
        return BaseResult<CurrentTenantUserDto>.Ok(new CurrentTenantUserDto
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            Role = user.Role,
            DepartmentCode = user.DepartmentCode,
            SubTenantId = user.SubTenantId,
            TenantId = result.Data.TenantId,
            TenantCode = result.Data.TenantCode,
        });
    }

    internal enum ManageScopeKind
    {
        None,
        TenantAdmin,
        SubTenantAdmin,
        DepartmentManager,
    }

    internal sealed record ManageScope(
        ManageScopeKind Kind, Guid? SubTenantId, string? DepartmentCode);

    private static async Task<ManageScope> ResolveManageScopeAsync(
        IUserService userService,
        IAuthenticatedUserService currentUser)
    {
        var isTenantAdmin = (await currentUser.GetUserRoles())
            .Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);
        var result = await userService.GetCurrentUserAsync();
        var me = result.Success ? result.Data : null;

        if (isTenantAdmin)
            return new ManageScope(ManageScopeKind.TenantAdmin, null, null);

        if (me is null)
            return new ManageScope(ManageScopeKind.None, null, null);

        if (string.Equals(me.Role, TenantLocalRoleTypes.SubTenantAdmin, StringComparison.OrdinalIgnoreCase)
            && me.SubTenantId is { } subTenantId)
            return new ManageScope(ManageScopeKind.SubTenantAdmin, subTenantId, null);

        if (string.Equals(me.Role, TenantLocalRoleTypes.DepartmentManager, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(me.DepartmentCode))
            return new ManageScope(ManageScopeKind.DepartmentManager, me.SubTenantId, me.DepartmentCode);

        return new ManageScope(ManageScopeKind.None, null, null);
    }

    private static bool CanManageUser(ManageScope scope, User target) => scope.Kind switch
    {
        ManageScopeKind.TenantAdmin => true,
        ManageScopeKind.SubTenantAdmin => scope.SubTenantId is not null && target.SubTenantId == scope.SubTenantId,
        ManageScopeKind.DepartmentManager => !string.IsNullOrWhiteSpace(scope.DepartmentCode)
            && string.Equals(target.DepartmentCode, scope.DepartmentCode, StringComparison.OrdinalIgnoreCase)
            && (scope.SubTenantId is null || target.SubTenantId == scope.SubTenantId),
        _ => false,
    };

    private static async Task<User?> LoadUserAsync(IUserService userService, Guid id)
    {
        var result = await userService.GetUserById(id.ToString());
        return result.Data as User;
    }

    private static readonly string[] TenantAdminAssignableRoles =
    {
        TenantLocalRoleTypes.TenantAdmin,
        TenantLocalRoleTypes.SubTenantAdmin,
        TenantLocalRoleTypes.DepartmentManager,
        TenantLocalRoleTypes.Member,
    };

    private static readonly string[] SubTenantAdminAssignableRoles =
    {
        TenantLocalRoleTypes.SubTenantAdmin,
        TenantLocalRoleTypes.DepartmentManager,
        TenantLocalRoleTypes.Member,
    };

    private static readonly string[] DepartmentManagerAssignableRoles =
    {
        TenantLocalRoleTypes.DepartmentManager,
        TenantLocalRoleTypes.Member,
    };

    private static string[] AssignableRoles(ManageScope scope) => scope.Kind switch
    {
        ManageScopeKind.TenantAdmin => TenantAdminAssignableRoles,
        ManageScopeKind.SubTenantAdmin => SubTenantAdminAssignableRoles,
        ManageScopeKind.DepartmentManager => DepartmentManagerAssignableRoles,
        _ => Array.Empty<string>(),
    };

    private static string? NormalizeAssignableRole(ManageScope scope, string? requestedRole)
    {
        var requested = string.IsNullOrWhiteSpace(requestedRole) ? TenantLocalRoleTypes.Member : requestedRole.Trim();
        return AssignableRoles(scope)
            .FirstOrDefault(r => string.Equals(r, requested, StringComparison.OrdinalIgnoreCase));
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<object>> GetById(
        IUserService userService,
        IAuthenticatedUserService currentUser,
        Guid id,
        CancellationToken ct = default)
    {
        var scope = await ResolveManageScopeAsync(userService, currentUser);
        if (scope.Kind is ManageScopeKind.None)
            return BaseResult<object>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem người dùng."));

        var existing = await LoadUserAsync(userService, id);
        if (existing is null)
            return BaseResult<object>.Failure(new Error(ErrorCode.UserNotFound, "Không tìm thấy người dùng"));

        if (!CanManageUser(scope, existing))
            return BaseResult<object>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xem người dùng này."));

        return BaseResult<object>.Ok(existing);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<CreatedUserDto>> Create(
        IUserService userService,
        IUserProvisioningService provisioning,
        IAuthenticatedUserService currentUser,
        IApplicationUnitOfWork uow,
        IAuditLogService audit,
        ITenantContext tenantContext,
        CreateUserRequest request,
        CancellationToken ct = default)
    {
        var scope = await ResolveManageScopeAsync(userService, currentUser);
        if (scope.Kind is ManageScopeKind.None)
            return BaseResult<CreatedUserDto>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền tạo người dùng."));

        var role = NormalizeAssignableRole(scope, request.Role);
        if (role is null)
            return BaseResult<CreatedUserDto>.Failure(
                new Error(ErrorCode.AccessDenied, "Bạn không có quyền tạo người dùng với vai trò này."));
        request.Role = role;

        if (scope.Kind is ManageScopeKind.DepartmentManager)
            request.DepartmentCode = scope.DepartmentCode;

        if (scope.Kind is ManageScopeKind.SubTenantAdmin or ManageScopeKind.DepartmentManager)
            request.SubTenantId = scope.SubTenantId;

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.FullName))
            return BaseResult<CreatedUserDto>.Failure(new Error(ErrorCode.BadRequest, "Email và họ tên là bắt buộc"));

        if (!DepartmentEnums.IsValidOrEmpty(request.DepartmentCode))
            return BaseResult<CreatedUserDto>.Failure(new Error(ErrorCode.BadRequest, "Phòng ban không hợp lệ"));

        if (request.SubTenantId is { } requestedSubTenantId)
        {
            var subTenant = uow.Repository<SubTenant>()
                .GetFirstOrDefault(x => !x.IsDeleted && x.Id == requestedSubTenantId);
            if (subTenant is null)
                return BaseResult<CreatedUserDto>.Failure(new Error(ErrorCode.BadRequest, "Công ty con không thuộc tenant hiện tại"));
        }

        var email = request.Email.Trim();
        var fullName = request.FullName.Trim();

        var provisioned = await provisioning.ProvisionAsync(
            request.Username ?? string.Empty, email, fullName, role, ct);
        if (!provisioned.Success || provisioned.Data is null)
            return BaseResult<CreatedUserDto>.Failure(
                provisioned.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không tạo được tài khoản đăng nhập"));

        var created = await userService.CreateUser(new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            FullName = fullName,
            Role = role,
            SubTenantId = request.SubTenantId,
            DepartmentCode = DepartmentEnums.Normalize(request.DepartmentCode),
            ExternalUserId = provisioned.Data.Username,
            AuthProvider = "keycloak"
        });

        if (!created.Success)
            return BaseResult<CreatedUserDto>.Failure(
                created.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không lưu được người dùng"));

        await audit.WriteAsync(
            "user.created",
            "users",
            created.Data,
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["email"] = email,
                ["fullName"] = fullName,
                ["role"] = role,
                ["departmentCode"] = DepartmentEnums.Normalize(request.DepartmentCode),
                ["subTenantId"] = request.SubTenantId?.ToString(),
            });

        return BaseResult<CreatedUserDto>.Ok(new CreatedUserDto
        {
            Id = Guid.TryParse(created.Data, out var userId) ? userId : Guid.Empty,
            Email = email,
            Username = provisioned.Data.Username,
            TemporaryPassword = provisioned.Data.TemporaryPassword,
            InviteEmailSent = provisioned.Data.InviteEmailSent,
            AccountAlreadyExisted = provisioned.Data.AlreadyExisted
        });
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<bool>> Update(
        IUserService userService,
        IUserProvisioningService provisioning,
        IAuthenticatedUserService currentUser,
        IApplicationUnitOfWork uow,
        IAuditLogService audit,
        ITenantContext tenantContext,
        Guid id,
        UpdateUserRequest request,
        CancellationToken ct = default)
    {
        var scope = await ResolveManageScopeAsync(userService, currentUser);
        if (scope.Kind is ManageScopeKind.None)
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền cập nhật người dùng."));

        var existing = await LoadUserAsync(userService, id);
        if (existing is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.UserNotFound, "Không tìm thấy người dùng"));

        if (!CanManageUser(scope, existing))
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền cập nhật người dùng này."));

        var role = NormalizeAssignableRole(scope, request.Role ?? existing.Role);
        if (role is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền gán vai trò này."));

        if (!DepartmentEnums.IsValidOrEmpty(request.DepartmentCode))
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Phòng ban không hợp lệ"));

        if (scope.Kind is ManageScopeKind.DepartmentManager)
            request.DepartmentCode = scope.DepartmentCode;

        var subTenantId = scope.Kind is ManageScopeKind.TenantAdmin ? request.SubTenantId : existing.SubTenantId;
        if (subTenantId is { } targetSubTenantId)
        {
            var subTenant = uow.Repository<SubTenant>()
                .GetFirstOrDefault(x => !x.IsDeleted && x.Id == targetSubTenantId);
            if (subTenant is null)
                return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Công ty con không thuộc tenant hiện tại"));
        }

        var isActive = request.IsActive ?? existing.IsActive;

        var result = await userService.UpdateUser(id.ToString(), new User
        {
            Id = id,
            Email = string.IsNullOrWhiteSpace(request.Email) ? existing.Email : request.Email.Trim(),
            FullName = string.IsNullOrWhiteSpace(request.FullName) ? existing.FullName : request.FullName.Trim(),
            Role = role,
            SubTenantId = subTenantId,
            DepartmentCode = DepartmentEnums.Normalize(request.DepartmentCode),
            IsActive = isActive,
        });

        if (!result.Success)
            return result;

        if (!string.IsNullOrWhiteSpace(existing.ExternalUserId))
        {
            if (!string.Equals(existing.Role, role, StringComparison.OrdinalIgnoreCase))
                await provisioning.SyncRoleAsync(existing.ExternalUserId!, role, ct);
            if (existing.IsActive != isActive)
                await provisioning.SetEnabledAsync(existing.ExternalUserId!, isActive, ct);
        }

        await audit.WriteAsync(
            isActive ? "user.updated" : "user.locked",
            "users",
            id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["email"] = request.Email,
                ["fullName"] = request.FullName,
                ["role"] = role,
                ["departmentCode"] = DepartmentEnums.Normalize(request.DepartmentCode),
                ["subTenantId"] = subTenantId?.ToString(),
                ["isActive"] = isActive,
            });

        return result;
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public Task<BaseResult<List<string>>> GetRoles(IUserService userService, Guid id, CancellationToken ct = default)
        => userService.GetUserRoles(id.ToString());

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public Task<BaseResult<bool>> UpdateRoles(IUserService userService, Guid id, List<string> roles, CancellationToken ct = default)
        => userService.UpdateUserRoles(id.ToString(), roles);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<bool>> Delete(
        IUserService userService,
        IAuthenticatedUserService currentUser,
        IAuditLogService audit,
        ITenantContext tenantContext,
        Guid id,
        CancellationToken ct = default)
    {
        var scope = await ResolveManageScopeAsync(userService, currentUser);
        if (scope.Kind is not (ManageScopeKind.TenantAdmin or ManageScopeKind.SubTenantAdmin))
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xoá người dùng."));

        var existing = await LoadUserAsync(userService, id);
        if (existing is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.UserNotFound, "Không tìm thấy người dùng"));

        if (!CanManageUser(scope, existing))
            return BaseResult<bool>.Failure(new Error(ErrorCode.AccessDenied, "Bạn không có quyền xoá người dùng này."));

        var result = await userService.DeleteUser(id.ToString());
        if (!result.Success)
            return result;

        await audit.WriteAsync(
            "user.deleted",
            "users",
            id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["email"] = existing.Email,
                ["fullName"] = existing.FullName,
                ["role"] = existing.Role,
            });

        return result;
    }

    public record CreateUserRequest
    {
        public string? Username { get; set; }
        public string Email { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string? Role { get; set; }
        public Guid? SubTenantId { get; set; }
        public string? DepartmentCode { get; set; }
    }

    public record UpdateUserRequest
    {
        public string Email { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string? Role { get; set; }
        public Guid? SubTenantId { get; set; }
        public string? DepartmentCode { get; set; }
        public bool? IsActive { get; set; }
    }
}
