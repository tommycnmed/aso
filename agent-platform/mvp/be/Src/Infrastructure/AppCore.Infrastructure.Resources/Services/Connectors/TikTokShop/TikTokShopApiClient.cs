using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors.TikTokShop;

public sealed class TikTokApiException(string message) : Exception(message);

public sealed record TikTokShopInfo(string Id, string Name, string Region, string Cipher);

public sealed record TikTokPagedResult(IReadOnlyList<FetchedRecord> Records, string? NextPageToken);

public sealed class TikTokShopApiClient : IDisposable
{
    private const string ShopsPath = "/seller/202309/shops";
    private const string ProductsSearchPath = "/product/202309/products/search";
    private const string OrdersSearchPath = "/order/202309/orders/search";

    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly ILogger<TikTokShopApiClient> _logger;
    private readonly IConnectorRequestLogger _requestLogger;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly ConcurrentDictionary<string, (string AccessToken, DateTimeOffset ExpiresAt)> _refreshedTokens = new();
    private string? _resolvedShopCipher;

    public TikTokShopApiClient(IIntegrationSettingsProvider settingsProvider, ILogger<TikTokShopApiClient> logger, IConnectorRequestLogger requestLogger)
    {
        _settingsProvider = settingsProvider;
        _logger = logger;
        _requestLogger = requestLogger;
        _http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(5, settingsProvider.TikTok.RequestTimeoutSeconds)),
        };
    }

    private TikTokSettings Settings => _settingsProvider.TikTok;

    public bool IsConfigured => Settings.IsConfigured;

    public async Task<string> GetAccessTokenAsync(Connection connection, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(connection.AccessTokenEncrypted)
            && (connection.TokenExpiresAt is null || connection.TokenExpiresAt > DateTimeOffset.UtcNow))
            return connection.AccessTokenEncrypted!;

        if (!string.IsNullOrWhiteSpace(Settings.AccessToken))
            return Settings.AccessToken;

        var refreshToken = !string.IsNullOrWhiteSpace(connection.RefreshTokenEncrypted)
            ? connection.RefreshTokenEncrypted!
            : Settings.RefreshToken;

        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new InvalidOperationException(
                "TikTok chưa có access token/refresh token — mở cấu hình hệ thống (mục Integrations) để nhập AccessToken hoặc RefreshToken rồi thử lại.");

        if (_refreshedTokens.TryGetValue(refreshToken, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
            return cached.AccessToken;

        await _refreshLock.WaitAsync(ct);
        try
        {
            if (_refreshedTokens.TryGetValue(refreshToken, out cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
                return cached.AccessToken;

            var refreshed = await RefreshTokenAsync(refreshToken, ct);
            _refreshedTokens[refreshToken] = (refreshed.AccessToken, refreshed.ExpiresAt);

            connection.AccessTokenEncrypted = refreshed.AccessToken;
            if (!string.IsNullOrWhiteSpace(refreshed.RefreshToken))
                connection.RefreshTokenEncrypted = refreshed.RefreshToken;
            connection.TokenExpiresAt = refreshed.ExpiresAt;

            _logger.LogInformation("TikTok access token đã refresh (hết hạn lúc {ExpiresAt:u}).", refreshed.ExpiresAt);
            return refreshed.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt)> RefreshTokenAsync(
        string refreshToken, CancellationToken ct)
    {
        var url = $"{Settings.AuthBaseUrl.TrimEnd('/')}/api/v2/token/refresh"
                  + $"?app_key={Uri.EscapeDataString(Settings.AppKey)}"
                  + $"&app_secret={Uri.EscapeDataString(Settings.AppSecret)}"
                  + $"&refresh_token={Uri.EscapeDataString(refreshToken)}"
                  + "&grant_type=refresh_token";

        using var response = await _http.GetAsync(url, ct);
        var payload = await response.Content.ReadAsStringAsync(ct);
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        var code = root.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : -1;
        if (code != 0)
        {
            var message = root.TryGetProperty("message", out var messageElement) ? messageElement.GetString()
                : root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString()
                : payload;
            throw new TikTokApiException($"Refresh token TikTok thất bại (code {code}): {message}");
        }

        var data = root.GetProperty("data");
        var accessToken = data.GetProperty("access_token").GetString()
            ?? throw new TikTokApiException("TikTok không trả về access_token khi refresh.");
        var newRefreshToken = data.TryGetProperty("refresh_token", out var refreshElement) ? refreshElement.GetString() : null;
        var expiresIn = data.TryGetProperty("access_token_expire_in", out var expireElement) && expireElement.TryGetInt32(out var seconds)
            ? seconds
            : 24 * 3600;

        return (accessToken, newRefreshToken, DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300)));
    }

    public async Task<TikTokShopInfo> GetFirstShopAsync(Connection connection, CancellationToken ct)
    {
        var accessToken = await GetAccessTokenAsync(connection, ct);
        var data = await CallAsync(connection.Id, HttpMethod.Get, ShopsPath, accessToken, shopCipher: null, body: null, ct);

        if (!data.TryGetProperty("shops", out var shops) || shops.ValueKind != JsonValueKind.Array || shops.GetArrayLength() == 0)
            throw new InvalidOperationException("Ứng dụng TikTok chưa được authorize cho shop nào.");

        var shop = shops[0];
        return new TikTokShopInfo(
            Id: shop.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? string.Empty : string.Empty,
            Name: shop.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? string.Empty : string.Empty,
            Region: shop.TryGetProperty("region", out var regionElement) ? regionElement.GetString() ?? string.Empty : string.Empty,
            Cipher: shop.TryGetProperty("cipher", out var cipherElement) ? cipherElement.GetString() ?? string.Empty : string.Empty);
    }

    public async Task<string> ResolveShopCipherAsync(Connection connection, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(Settings.ShopCipher))
            return Settings.ShopCipher;
        if (!string.IsNullOrWhiteSpace(_resolvedShopCipher))
            return _resolvedShopCipher!;

        var shop = await GetFirstShopAsync(connection, ct);
        if (string.IsNullOrWhiteSpace(shop.Cipher))
            throw new InvalidOperationException("Không lấy được shop_cipher từ TikTok (shop chưa authorize ứng dụng?).");

        _resolvedShopCipher = shop.Cipher;
        if (string.IsNullOrWhiteSpace(connection.ExternalAccountName) && !string.IsNullOrWhiteSpace(shop.Name))
            connection.ExternalAccountName = shop.Name;
        return shop.Cipher;
    }

    public async Task<TikTokPagedResult> SearchProductsAsync(Connection connection, string? pageToken, CancellationToken ct)
    {
        var accessToken = await GetAccessTokenAsync(connection, ct);
        var shopCipher = await ResolveShopCipherAsync(connection, ct);
        var data = await CallAsync(connection.Id, HttpMethod.Post, ProductsSearchPath, accessToken, shopCipher, BuildSearchBody(pageToken), ct);
        return MapItems(data, "products");
    }

    public async Task<TikTokPagedResult> SearchOrdersAsync(Connection connection, string? pageToken, CancellationToken ct)
    {
        var accessToken = await GetAccessTokenAsync(connection, ct);
        var shopCipher = await ResolveShopCipherAsync(connection, ct);
        var body = BuildSearchBody(pageToken);
        body["sort_field"] = "create_time";
        body["sort_order"] = "DESC";
        var data = await CallAsync(connection.Id, HttpMethod.Post, OrdersSearchPath, accessToken, shopCipher, body, ct);
        return MapItems(data, "orders");
    }

    private Dictionary<string, object?> BuildSearchBody(string? pageToken)
    {
        var body = new Dictionary<string, object?>
        {
            ["page_size"] = Math.Clamp(Settings.PageSize, 1, 100),
        };
        if (!string.IsNullOrWhiteSpace(pageToken))
            body["page_token"] = pageToken;
        return body;
    }

    private static TikTokPagedResult MapItems(JsonElement data, string itemsKey)
    {
        var records = new List<FetchedRecord>();
        if (data.TryGetProperty(itemsKey, out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var payload = JsonValueConverter.ToDictionary(item);
                var externalId = item.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
                    ? idElement.GetString()!
                    : Guid.NewGuid().ToString("N");
                records.Add(new FetchedRecord(externalId, payload));
            }
        }

        var nextPageToken = data.TryGetProperty("next_page_token", out var tokenElement) && tokenElement.ValueKind == JsonValueKind.String
            ? tokenElement.GetString()
            : null;

        return new TikTokPagedResult(records, string.IsNullOrWhiteSpace(nextPageToken) ? null : nextPageToken);
    }

    private async Task<JsonElement> CallAsync(Guid connectionId, HttpMethod method, string path, string accessToken, string? shopCipher, object? body, CancellationToken ct)
    {
        var parameters = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["app_key"] = Settings.AppKey,
            ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrWhiteSpace(shopCipher))
            parameters["shop_cipher"] = shopCipher!;

        var bodyJson = body is null ? string.Empty : JsonSerializer.Serialize(body);
        var sign = GenerateSign(path, parameters, bodyJson);

        var query = string.Join("&", parameters.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
        var url = $"{Settings.ApiBaseUrl.TrimEnd('/')}{path}?{query}&sign={sign}";

        using var request = new HttpRequestMessage(method, url);
        request.Headers.TryAddWithoutValidation("x-tts-access-token", accessToken);
        if (bodyJson.Length > 0)
            request.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _requestLogger.LogAsync(connectionId, method.Method, path, null, null, $"Lỗi kết nối: {ex.Message}", false, (int)stopwatch.ElapsedMilliseconds);
            throw;
        }

        using (response)
        {
            var statusCode = (int)response.StatusCode;
            var payload = await response.Content.ReadAsStringAsync(ct);

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(payload);
            }
            catch (JsonException)
            {
                await _requestLogger.LogAsync(connectionId, method.Method, path, statusCode, null, $"Dữ liệu trả về không hợp lệ: {Truncate(payload)}", false, (int)stopwatch.ElapsedMilliseconds);
                throw new TikTokApiException($"TikTok trả về dữ liệu không hợp lệ (HTTP {statusCode}): {Truncate(payload)}");
            }

            using (document)
            {
                var root = document.RootElement;
                var code = root.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : -1;
                if (code != 0)
                {
                    var message = root.TryGetProperty("message", out var messageElement) ? messageElement.GetString()
                        : root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString()
                        : null;
                    var requestId = root.TryGetProperty("request_id", out var requestIdElement) ? requestIdElement.GetString() : null;
                    _logger.LogWarning("TikTok API {Path} lỗi code {Code}: {Message} (request_id={RequestId})", path, code, message, requestId);
                    await _requestLogger.LogAsync(connectionId, method.Method, path, statusCode, code.ToString(CultureInfo.InvariantCulture), message, false, (int)stopwatch.ElapsedMilliseconds);
                    throw new TikTokApiException(
                        $"TikTok API lỗi (code {code}): {message ?? "unknown"}"
                        + (string.IsNullOrEmpty(requestId) ? string.Empty : $" [request_id: {requestId}]"));
                }

                await _requestLogger.LogAsync(connectionId, method.Method, path, statusCode, "0", null, true, (int)stopwatch.ElapsedMilliseconds);

                if (!root.TryGetProperty("data", out var dataElement))
                    throw new TikTokApiException($"TikTok API không trả về 'data' (HTTP {statusCode}).");

                return dataElement.Clone();
            }
        }
    }

    private string GenerateSign(string path, IReadOnlyDictionary<string, string> parameters, string body)
    {
        var builder = new StringBuilder();
        builder.Append(path);
        foreach (var parameter in parameters)
            builder.Append(parameter.Key).Append(parameter.Value);
        builder.Append(body);

        var content = Settings.AppSecret + builder + Settings.AppSecret;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Settings.AppSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string Truncate(string value)
        => value.Length <= 300 ? value : value[..300] + "…";

    public void Dispose() => _http.Dispose();
}
