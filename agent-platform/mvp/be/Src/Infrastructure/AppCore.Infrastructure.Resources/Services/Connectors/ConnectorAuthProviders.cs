using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors;

public sealed class TikTokAuthProvider : IConnectorAuthProvider
{
    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly ILogger<TikTokAuthProvider> _logger;
    private readonly HttpClient _http;

    public TikTokAuthProvider(IIntegrationSettingsProvider settingsProvider, ILogger<TikTokAuthProvider> logger)
    {
        _settingsProvider = settingsProvider;
        _logger = logger;
        _http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(5, settingsProvider.TikTok.RequestTimeoutSeconds)),
        };
    }

    private TikTokSettings Settings => _settingsProvider.TikTok;

    public string ConnectorType => "tiktok";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Settings.AppKey) && !string.IsNullOrWhiteSpace(Settings.AppSecret);

    public ConnectorAuthUrlResult BuildAuthUrl(string state, string redirectUri)
    {
        if (!IsConfigured)
            return new ConnectorAuthUrlResult(
                false,
                null,
                "BE chưa cấu hình app TikTok Shop — mở cấu hình hệ thống (mục Integrations) để nhập App Key/App Secret.");

        var url = $"{Settings.AuthBaseUrl.TrimEnd('/')}/oauth/authorize"
                  + $"?app_key={Uri.EscapeDataString(Settings.AppKey)}"
                  + $"&state={Uri.EscapeDataString(state)}";
        return new ConnectorAuthUrlResult(true, url, null);
    }

    public async Task<ConnectorAuthExchangeResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default)
    {
        if (!IsConfigured)
            return ConnectorAuthExchangeResult.Fail("BE chưa cấu hình app TikTok Shop — mở cấu hình hệ thống (mục Integrations).");

        var url = $"{Settings.AuthBaseUrl.TrimEnd('/')}/api/v2/token/get"
                  + $"?app_key={Uri.EscapeDataString(Settings.AppKey)}"
                  + $"&app_secret={Uri.EscapeDataString(Settings.AppSecret)}"
                  + $"&auth_code={Uri.EscapeDataString(code)}"
                  + "&grant_type=authorization_code";

        try
        {
            using var response = await _http.GetAsync(url, ct);
            var payload = await response.Content.ReadAsStringAsync(ct);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            var codeValue = root.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : -1;
            if (codeValue != 0 || !root.TryGetProperty("data", out var data))
            {
                var message = root.TryGetProperty("message", out var messageElement) ? messageElement.GetString()
                    : root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString()
                    : payload;
                return ConnectorAuthExchangeResult.Fail($"TikTok từ chối đổi token (code {codeValue}): {message}");
            }

            var accessToken = data.TryGetProperty("access_token", out var accessElement) ? accessElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(accessToken))
                return ConnectorAuthExchangeResult.Fail("TikTok không trả về access_token.");

            var refreshToken = data.TryGetProperty("refresh_token", out var refreshElement) ? refreshElement.GetString() : null;
            var expiresIn = data.TryGetProperty("access_token_expire_in", out var expireElement) && expireElement.TryGetInt32(out var seconds)
                ? seconds
                : 24 * 3600;
            var sellerName = data.TryGetProperty("seller_name", out var sellerElement) ? sellerElement.GetString() : null;
            var region = data.TryGetProperty("seller_base_region", out var regionElement) ? regionElement.GetString() : null;

            var accountName = string.IsNullOrWhiteSpace(region) ? sellerName : $"{sellerName} ({region})";
            return new ConnectorAuthExchangeResult(
                accessToken!,
                refreshToken,
                DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300)),
                string.IsNullOrWhiteSpace(accountName) ? null : accountName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Đổi authorization code TikTok thất bại.");
            return ConnectorAuthExchangeResult.Fail($"Không gọi được TikTok token API: {ex.Message}");
        }
    }
}

public sealed class LarkAuthProvider : IConnectorAuthProvider
{
    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly ILogger<LarkAuthProvider> _logger;
    private readonly HttpClient _http;

    public LarkAuthProvider(IIntegrationSettingsProvider settingsProvider, ILogger<LarkAuthProvider> logger)
    {
        _settingsProvider = settingsProvider;
        _logger = logger;
        _http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(5, settingsProvider.Lark.RequestTimeoutSeconds)),
        };
    }

    private LarkSettings Settings => _settingsProvider.Lark;

    public string ConnectorType => "lark";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Settings.AppId) && !string.IsNullOrWhiteSpace(Settings.AppSecret);

    public ConnectorAuthUrlResult BuildAuthUrl(string state, string redirectUri)
    {
        if (!IsConfigured)
            return new ConnectorAuthUrlResult(
                false,
                null,
                "BE chưa cấu hình app Lark — mở cấu hình hệ thống (mục Integrations) để nhập App ID/App Secret.");

        var url = $"{Settings.AuthBaseUrl.TrimEnd('/')}/open-apis/authen/v1/authorize"
                  + $"?client_id={Uri.EscapeDataString(Settings.AppId)}"
                  + $"&redirect_uri={Uri.EscapeDataString(redirectUri)}"
                  + $"&state={Uri.EscapeDataString(state)}";
        if (!string.IsNullOrWhiteSpace(Settings.Scopes))
            url += $"&scope={Uri.EscapeDataString(Settings.Scopes)}";

        return new ConnectorAuthUrlResult(true, url, null);
    }

    public async Task<ConnectorAuthExchangeResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default)
    {
        if (!IsConfigured)
            return ConnectorAuthExchangeResult.Fail("BE chưa cấu hình app Lark — mở cấu hình hệ thống (mục Integrations).");

        var url = $"{Settings.BaseUrl.TrimEnd('/')}/authen/v2/oauth/token";
        var body = JsonSerializer.Serialize(new
        {
            grant_type = "authorization_code",
            client_id = Settings.AppId,
            client_secret = Settings.AppSecret,
            code,
            redirect_uri = redirectUri,
        });

        try
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(url, content, ct);
            var payload = await response.Content.ReadAsStringAsync(ct);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            if (!IsSuccessCode(root))
            {
                var error = root.TryGetProperty("error_description", out var descElement) ? descElement.GetString()
                    : root.TryGetProperty("error", out var errorElement) ? errorElement.GetString()
                    : payload;
                return ConnectorAuthExchangeResult.Fail($"Lark từ chối đổi token: {error}");
            }

            var accessToken = root.TryGetProperty("access_token", out var accessElement) ? accessElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(accessToken))
                return ConnectorAuthExchangeResult.Fail("Lark không trả về access_token.");

            var refreshToken = root.TryGetProperty("refresh_token", out var refreshElement) ? refreshElement.GetString() : null;
            var expiresIn = root.TryGetProperty("expires_in", out var expireElement) && expireElement.TryGetInt32(out var seconds)
                ? seconds
                : 7200;

            var accountName = await TryGetUserNameAsync(accessToken!, ct);
            return new ConnectorAuthExchangeResult(
                accessToken!,
                refreshToken,
                DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300)),
                accountName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Đổi authorization code Lark thất bại.");
            return ConnectorAuthExchangeResult.Fail($"Không gọi được Lark token API: {ex.Message}");
        }
    }

    private static bool IsSuccessCode(JsonElement root)
    {
        if (!root.TryGetProperty("code", out var codeElement))
            return false;

        return codeElement.ValueKind switch
        {
            JsonValueKind.String => codeElement.GetString() == "0",
            JsonValueKind.Number => codeElement.TryGetInt64(out var value) && value == 0,
            _ => false,
        };
    }

    private async Task<string?> TryGetUserNameAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{Settings.BaseUrl.TrimEnd('/')}/authen/v1/user_info");
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {accessToken}");
            using var response = await _http.SendAsync(request, ct);
            var payload = await response.Content.ReadAsStringAsync(ct);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            if (IsSuccessCode(root)
                && root.TryGetProperty("data", out var data)
                && data.TryGetProperty("name", out var nameElement))
                return nameElement.GetString();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không lấy được tên người dùng Lark sau khi kết nối.");
        }

        return null;
    }
}
