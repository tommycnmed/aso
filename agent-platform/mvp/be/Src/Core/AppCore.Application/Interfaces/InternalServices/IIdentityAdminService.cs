using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface IIdentityAdminService
{
    Task<ProvisionUserResult> EnsureUserAsync(string username, string email, string fullName, string realmRole, CancellationToken ct = default);

    Task<InitialCredentialResult> IssueInitialCredentialAsync(string username, CancellationToken ct = default);

    Task<bool> SendPasswordSetupEmailAsync(string username, CancellationToken ct = default);

    Task<bool> SyncRealmRoleAsync(string username, string realmRole, CancellationToken ct = default);

    Task<bool> SetEnabledAsync(string username, bool enabled, CancellationToken ct = default);

    Task<bool> DeleteUserAsync(string username, CancellationToken ct = default);
}

public record ProvisionUserResult
{
    public bool Success { get; init; }
    public bool AlreadyExisted { get; init; }
    public string? Username { get; init; }
    public string? Error { get; init; }

    public static ProvisionUserResult Ok(string username, bool alreadyExisted = false)
        => new() { Success = true, Username = username, AlreadyExisted = alreadyExisted };

    public static ProvisionUserResult Fail(string error)
        => new() { Success = false, Error = error };
}

public record InitialCredentialResult
{
    public string? TemporaryPassword { get; init; }
    public bool InviteEmailSent { get; init; }
}
