using AppCore.Application.Wrappers;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface IUserProvisioningService
{
    Task<BaseResult<ProvisionedUser>> ProvisionAsync(string username, string email, string fullName, string localRole, CancellationToken ct = default);

    Task<BaseResult<InitialCredentialResult>> ResetPasswordAsync(string username, CancellationToken ct = default);

    Task<bool> SyncRoleAsync(string username, string localRole, CancellationToken ct = default);

    Task<bool> SetEnabledAsync(string username, bool enabled, CancellationToken ct = default);

    Task<bool> DeleteAccountAsync(string username, CancellationToken ct = default);
}

public record ProvisionedUser
{
    public string Username { get; init; } = null!;
    public string? TemporaryPassword { get; init; }
    public bool InviteEmailSent { get; init; }
    public bool AlreadyExisted { get; init; }
}
