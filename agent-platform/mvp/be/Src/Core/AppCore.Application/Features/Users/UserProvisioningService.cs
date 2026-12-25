using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Enums;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Users;

public class UserProvisioningService(IIdentityAdminService identityAdmin) : IUserProvisioningService
{
    public async Task<BaseResult<ProvisionedUser>> ProvisionAsync(
        string username,
        string email,
        string fullName,
        string localRole,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email))
            return BaseResult<ProvisionedUser>.Failure(new Error(ErrorCode.BadRequest, "Email là bắt buộc"));

        var loginName = string.IsNullOrWhiteSpace(username) ? email.Trim() : username.Trim();
        if (loginName.Any(char.IsWhiteSpace))
            return BaseResult<ProvisionedUser>.Failure(
                new Error(ErrorCode.BadRequest, "Tên đăng nhập không được chứa khoảng trắng"));

        var realmRole = MapRealmRole(localRole);

        var provisioned = await identityAdmin.EnsureUserAsync(loginName, email.Trim(), fullName, realmRole, ct);
        if (!provisioned.Success || string.IsNullOrWhiteSpace(provisioned.Username))
            return BaseResult<ProvisionedUser>.Failure(
                new Error(ErrorCode.BadRequest, provisioned.Error ?? "Không tạo được tài khoản đăng nhập"));

        if (provisioned.AlreadyExisted)
            return BaseResult<ProvisionedUser>.Ok(new ProvisionedUser
            {
                Username = provisioned.Username,
                AlreadyExisted = true
            });

        var credential = await identityAdmin.IssueInitialCredentialAsync(provisioned.Username, ct);

        return BaseResult<ProvisionedUser>.Ok(new ProvisionedUser
        {
            Username = provisioned.Username,
            TemporaryPassword = credential.TemporaryPassword,
            InviteEmailSent = credential.InviteEmailSent
        });
    }

    internal static string MapRealmRole(string? localRole)
        => string.Equals(localRole, SystemRoleTypes.Tenant.Admin, StringComparison.OrdinalIgnoreCase)
            ? SystemRoleTypes.Tenant.Admin
            : SystemRoleTypes.Tenant.User;

    public async Task<BaseResult<InitialCredentialResult>> ResetPasswordAsync(string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username))
            return BaseResult<InitialCredentialResult>.Failure(
                new Error(ErrorCode.BadRequest, "Người dùng chưa được liên kết tài khoản đăng nhập"));

        var credential = await identityAdmin.IssueInitialCredentialAsync(username, ct);

        if (credential.TemporaryPassword is null && !credential.InviteEmailSent)
            return BaseResult<InitialCredentialResult>.Failure(
                new Error(ErrorCode.BadRequest, "Không đặt lại được mật khẩu trên hệ thống xác thực"));

        return BaseResult<InitialCredentialResult>.Ok(credential);
    }

    public Task<bool> SyncRoleAsync(string username, string localRole, CancellationToken ct = default)
        => string.IsNullOrWhiteSpace(username)
            ? Task.FromResult(true)
            : identityAdmin.SyncRealmRoleAsync(username, MapRealmRole(localRole), ct);

    public Task<bool> SetEnabledAsync(string username, bool enabled, CancellationToken ct = default)
        => string.IsNullOrWhiteSpace(username)
            ? Task.FromResult(true)
            : identityAdmin.SetEnabledAsync(username, enabled, ct);

    public Task<bool> DeleteAccountAsync(string username, CancellationToken ct = default)
        => string.IsNullOrWhiteSpace(username)
            ? Task.FromResult(true)
            : identityAdmin.DeleteUserAsync(username, ct);
}
