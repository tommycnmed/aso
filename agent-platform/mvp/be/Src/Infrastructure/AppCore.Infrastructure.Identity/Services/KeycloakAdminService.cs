using AppCore.Application.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Identity.Services;

public class KeycloakAdminService : IIdentityAdminService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private static readonly string[] ManagedRealmRoles = ["TenantAdmin", "TenantUser"];

    private readonly KeycloakAdminSettings _settings;
    private readonly string _tokenUrl;
    private readonly string _realm;
    private readonly string _adminBase;
    private readonly ILogger<KeycloakAdminService>? _logger;

    private static string? _cachedToken;
    private static DateTimeOffset _cachedTokenExpiresAt = DateTimeOffset.MinValue;

    public KeycloakAdminService(JwtSettings jwtSettings, KeycloakAdminSettings settings, ILogger<KeycloakAdminService>? logger = null)
    {
        _settings = settings;
        _logger = logger;

        var authority = (jwtSettings.Authority ?? string.Empty).TrimEnd('/');
        var marker = authority.LastIndexOf("/realms/", StringComparison.OrdinalIgnoreCase);
        if (marker < 0)
            throw new InvalidOperationException("JwtSettings:Authority phải có dạng {base}/realms/{realm}");

        var baseUrl = authority[..marker];
        _realm = authority[(marker + "/realms/".Length)..];
        _tokenUrl = $"{authority}/protocol/openid-connect/token";
        _adminBase = $"{baseUrl}/admin/realms/{_realm}";
    }

    public async Task<ProvisionUserResult> EnsureUserAsync(string username, string email, string fullName, string realmRole, CancellationToken ct = default)
    {
        username = (username ?? string.Empty).Trim();
        email = (email ?? string.Empty).Trim();

        try
        {
            var token = await GetAdminTokenAsync(ct);

            var existingId = await FindUserIdAsync(token, username, ct);
            if (existingId is not null)
            {
                await GrantRealmRoleAsync(token, existingId, realmRole, ct);
                return ProvisionUserResult.Ok(username, alreadyExisted: true);
            }

            var (firstName, lastName) = SplitName(fullName);
            var payload = new Dictionary<string, object?>
            {
                ["username"] = username,
                ["email"] = email,
                ["firstName"] = firstName,
                ["lastName"] = lastName,
                ["enabled"] = true,
                ["emailVerified"] = true,
                ["attributes"] = new Dictionary<string, object?> { ["fullName"] = fullName }
            };

            using var createResponse = await Http.SendAsync(
                Authorized(HttpMethod.Post, $"{_adminBase}/users", token, JsonContent.Create(payload)), ct);

            if (createResponse.StatusCode == HttpStatusCode.Conflict)
                return ProvisionUserResult.Fail("Tên đăng nhập hoặc email đã tồn tại trên hệ thống xác thực");

            if (!createResponse.IsSuccessStatusCode)
            {
                var body = await createResponse.Content.ReadAsStringAsync(ct);
                _logger?.LogError("Keycloak tạo user thất bại ({Status}): {Body}", (int)createResponse.StatusCode, body);
                return ProvisionUserResult.Fail($"Không tạo được tài khoản đăng nhập ({(int)createResponse.StatusCode})");
            }

            var createdId = await FindUserIdAsync(token, username, ct);
            if (createdId is null)
                return ProvisionUserResult.Fail("Đã tạo tài khoản nhưng không đọc lại được thông tin");

            await GrantRealmRoleAsync(token, createdId, realmRole, ct);
            return ProvisionUserResult.Ok(username);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Lỗi khi provision user {Email} trên Keycloak", email);
            return ProvisionUserResult.Fail("Không kết nối được hệ thống xác thực");
        }
    }

    public async Task<InitialCredentialResult> IssueInitialCredentialAsync(string username, CancellationToken ct = default)
    {
        if (_settings.SendInviteEmail)
        {
            var sent = await SendPasswordSetupEmailAsync(username, ct);
            if (sent) return new InitialCredentialResult { InviteEmailSent = true };
            _logger?.LogWarning("Không gửi được email đặt mật khẩu cho {Username}; chuyển sang mật khẩu tạm", username);
        }

        var temporaryPassword = GenerateTemporaryPassword();
        var ok = await ResetTemporaryPasswordAsync(username, temporaryPassword, ct);
        return ok
            ? new InitialCredentialResult { TemporaryPassword = temporaryPassword }
            : new InitialCredentialResult();
    }

    private async Task<bool> ResetTemporaryPasswordAsync(string username, string temporaryPassword, CancellationToken ct)
    {
        var token = await GetAdminTokenAsync(ct);
        var userId = await FindUserIdAsync(token, username, ct);
        if (userId is null) return false;

        var payload = new Dictionary<string, object?>
        {
            ["type"] = "password",
            ["value"] = temporaryPassword,
            ["temporary"] = true
        };

        using var response = await Http.SendAsync(
            Authorized(HttpMethod.Put, $"{_adminBase}/users/{userId}/reset-password", token, JsonContent.Create(payload)), ct);

        if (!response.IsSuccessStatusCode)
            _logger?.LogError("Keycloak reset password thất bại ({Status}) cho {Username}", (int)response.StatusCode, username);

        return response.IsSuccessStatusCode;
    }

    public async Task<bool> SendPasswordSetupEmailAsync(string username, CancellationToken ct = default)
    {
        var token = await GetAdminTokenAsync(ct);
        var userId = await FindUserIdAsync(token, username, ct);
        if (userId is null) return false;

        var body = JsonContent.Create(new[] { "UPDATE_PASSWORD" });
        using var response = await Http.SendAsync(
            Authorized(HttpMethod.Put, $"{_adminBase}/users/{userId}/execute-actions-email?lifespan=86400", token, body), ct);

        if (!response.IsSuccessStatusCode)
            _logger?.LogError("Keycloak gửi email đặt mật khẩu thất bại ({Status}) cho {Username}", (int)response.StatusCode, username);

        return response.IsSuccessStatusCode;
    }

    public async Task<bool> SyncRealmRoleAsync(string username, string realmRole, CancellationToken ct = default)
    {
        var token = await GetAdminTokenAsync(ct);
        var userId = await FindUserIdAsync(token, username, ct);
        if (userId is null) return false;

        var current = await GetRealmRolesAsync(token, userId, ct);
        var removable = current
            .Where(r => ManagedRealmRoles.Contains(r.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (removable.Count > 0)
        {
            using var removeResponse = await Http.SendAsync(
                Authorized(HttpMethod.Delete, $"{_adminBase}/users/{userId}/role-mappings/realm", token,
                    JsonContent.Create(removable)), ct);

            if (!removeResponse.IsSuccessStatusCode)
                _logger?.LogWarning("Gỡ role cũ của {Username} thất bại ({Status})", username, (int)removeResponse.StatusCode);
        }

        await GrantRealmRoleAsync(token, userId, realmRole, ct);
        return true;
    }

    public async Task<bool> SetEnabledAsync(string username, bool enabled, CancellationToken ct = default)
    {
        var token = await GetAdminTokenAsync(ct);
        var userId = await FindUserIdAsync(token, username, ct);
        if (userId is null) return false;

        var payload = new Dictionary<string, object?> { ["enabled"] = enabled };
        using var response = await Http.SendAsync(
            Authorized(HttpMethod.Put, $"{_adminBase}/users/{userId}", token, JsonContent.Create(payload)), ct);

        if (!response.IsSuccessStatusCode)
            _logger?.LogError("Keycloak đổi trạng thái {Username} thất bại ({Status})", username, (int)response.StatusCode);

        return response.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteUserAsync(string username, CancellationToken ct = default)
    {
        var token = await GetAdminTokenAsync(ct);
        var userId = await FindUserIdAsync(token, username, ct);
        if (userId is null) return true;

        using var response = await Http.SendAsync(
            Authorized(HttpMethod.Delete, $"{_adminBase}/users/{userId}", token), ct);

        if (response.StatusCode == HttpStatusCode.NotFound) return true;

        if (!response.IsSuccessStatusCode)
            _logger?.LogError("Keycloak xoá {Username} thất bại ({Status})", username, (int)response.StatusCode);

        return response.IsSuccessStatusCode;
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken ct)
    {
        if (_cachedToken is not null && DateTimeOffset.UtcNow < _cachedTokenExpiresAt)
            return _cachedToken;

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _settings.ClientId,
            ["client_secret"] = _settings.ClientSecret
        });

        using var response = await Http.PostAsync(_tokenUrl, content, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Không lấy được token admin Keycloak ({(int)response.StatusCode}): {body}");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("Keycloak trả về token rỗng");

        _cachedToken = token.AccessToken;
        _cachedTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(30, token.ExpiresIn - 30));
        return _cachedToken;
    }

    private async Task<string?> FindUserIdAsync(string token, string username, CancellationToken ct)
    {
        var url = $"{_adminBase}/users?exact=true&username={Uri.EscapeDataString(username)}";
        using var request = Authorized(HttpMethod.Get, url, token);
        using var response = await Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var users = await response.Content.ReadFromJsonAsync<List<UserRepresentation>>(cancellationToken: ct);
        return users?.Count > 0 ? users[0].Id : null;
    }

    private async Task GrantRealmRoleAsync(string token, string userId, string realmRole, CancellationToken ct)
    {        using var roleRequest = Authorized(HttpMethod.Get, $"{_adminBase}/roles/{Uri.EscapeDataString(realmRole)}", token);
        using var roleResponse = await Http.SendAsync(roleRequest, ct);
        if (!roleResponse.IsSuccessStatusCode)
        {
            _logger?.LogWarning("Không tìm thấy realm role {Role} trên Keycloak", realmRole);
            return;
        }

        var role = await roleResponse.Content.ReadFromJsonAsync<RoleRepresentation>(cancellationToken: ct);
        if (role is null) return;

        var body = JsonContent.Create(new[] { role });
        using var assignResponse = await Http.SendAsync(
            Authorized(HttpMethod.Post, $"{_adminBase}/users/{userId}/role-mappings/realm", token, body), ct);

        if (!assignResponse.IsSuccessStatusCode)
            _logger?.LogError("Gán role {Role} cho {UserId} thất bại ({Status})", realmRole, userId, (int)assignResponse.StatusCode);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<List<RoleRepresentation>> GetRealmRolesAsync(string token, string userId, CancellationToken ct)
    {
        using var request = Authorized(HttpMethod.Get, $"{_adminBase}/users/{userId}/role-mappings/realm", token);
        using var response = await Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return [];

        return await response.Content.ReadFromJsonAsync<List<RoleRepresentation>>(cancellationToken: ct) ?? [];
    }

    private static (string FirstName, string LastName) SplitName(string fullName)
    {
        var parts = (fullName ?? string.Empty).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return (string.Empty, string.Empty);
        if (parts.Length == 1) return (parts[0], string.Empty);
        return (string.Join(' ', parts[..^1]), parts[^1]);
    }

    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%&*";
        const string all = upper + lower + digits + symbols;

        var chars = new List<char>
        {
            upper[Random.Shared.Next(upper.Length)],
            lower[Random.Shared.Next(lower.Length)],
            digits[Random.Shared.Next(digits.Length)],
            symbols[Random.Shared.Next(symbols.Length)]
        };
        while (chars.Count < 12)
            chars.Add(all[Random.Shared.Next(all.Length)]);

        for (var i = chars.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string([.. chars]);
    }

    private sealed record TokenResponse
    {
        [JsonPropertyName("access_token")] public string AccessToken { get; init; } = null!;
        [JsonPropertyName("expires_in")] public int ExpiresIn { get; init; }
    }

    private sealed record UserRepresentation
    {
        [JsonPropertyName("id")] public string Id { get; init; } = null!;
    }

    private sealed record RoleRepresentation
    {
        [JsonPropertyName("id")] public string Id { get; init; } = null!;
        [JsonPropertyName("name")] public string Name { get; init; } = null!;
    }
}

public class KeycloakAdminSettings
{
    public string ClientId { get; set; } = "user-admin";
    public string ClientSecret { get; set; } = string.Empty;
    public bool SendInviteEmail { get; set; }
}
