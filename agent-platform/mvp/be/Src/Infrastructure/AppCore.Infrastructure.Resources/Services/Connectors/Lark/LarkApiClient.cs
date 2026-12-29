using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors.Lark;

public sealed class LarkApiException(string message) : Exception(message);

public sealed record LarkFileInfo(string Token, string Name, string Type);

public sealed record LarkTableInfo(string TableId, string Name);

public sealed record LarkWikiNode(string ObjToken, string ObjType, string? Title);

public sealed class LarkApiClient : IDisposable
{
    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly ILogger<LarkApiClient> _logger;
    private readonly IConnectorRequestLogger _requestLogger;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly ConcurrentDictionary<string, (string AccessToken, DateTimeOffset ExpiresAt)> _refreshedTokens = new();
    private string? _tenantAccessToken;
    private DateTimeOffset _tenantTokenExpiresAt;

    public LarkApiClient(IIntegrationSettingsProvider settingsProvider, ILogger<LarkApiClient> logger, IConnectorRequestLogger requestLogger)
    {
        _settingsProvider = settingsProvider;
        _logger = logger;
        _requestLogger = requestLogger;
        _http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(5, settingsProvider.Lark.RequestTimeoutSeconds)),
        };
    }

    private LarkSettings Settings => _settingsProvider.Lark;

    private string ApiUrl(string path) => $"{Settings.BaseUrl.TrimEnd('/')}/{path}";

    public bool IsConfigured => Settings.IsConfigured;

    public async Task<string> GetTenantAccessTokenAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_tenantAccessToken) && _tenantTokenExpiresAt > DateTimeOffset.UtcNow)
            return _tenantAccessToken!;

        await _tokenLock.WaitAsync(ct);
        try
        {
            if (!string.IsNullOrWhiteSpace(_tenantAccessToken) && _tenantTokenExpiresAt > DateTimeOffset.UtcNow)
                return _tenantAccessToken!;

            var body = JsonSerializer.Serialize(new { app_id = Settings.AppId, app_secret = Settings.AppSecret });
            using var response = await _http.PostAsync(
                ApiUrl("auth/v3/tenant_access_token/internal"),
                new StringContent(body, Encoding.UTF8, "application/json"),
                ct);
            var payload = await response.Content.ReadAsStringAsync(ct);

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(payload);
            }
            catch (JsonException)
            {
                throw new LarkApiException($"Lark trả về dữ liệu không hợp lệ khi lấy token (HTTP {(int)response.StatusCode}).");
            }

            using (document)
            {
                var root = document.RootElement;
                var code = root.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : -1;
                if (code != 0)
                {
                    var message = root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString() : payload;
                    throw new LarkApiException($"Lark lấy tenant_access_token thất bại (code {code}): {message}");
                }

                var token = root.TryGetProperty("tenant_access_token", out var tokenElement) ? tokenElement.GetString()
                    : root.TryGetProperty("data", out var dataElement) && dataElement.TryGetProperty("tenant_access_token", out var nestedToken)
                        ? nestedToken.GetString()
                        : null;
                if (string.IsNullOrWhiteSpace(token))
                    throw new LarkApiException("Lark không trả về tenant_access_token.");

                var expire = root.TryGetProperty("expire", out var expireElement) && expireElement.TryGetInt32(out var seconds)
                    ? seconds
                    : root.TryGetProperty("data", out var dataForExpire) && dataForExpire.TryGetProperty("expire", out var nestedExpire) && nestedExpire.TryGetInt32(out var nestedSeconds)
                        ? nestedSeconds
                        : 7200;

                _tenantAccessToken = token;
                _tenantTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expire - 300));
                return token!;
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    public async Task<string> GetAccessTokenAsync(Connection connection, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(connection.AccessTokenEncrypted)
            && (connection.TokenExpiresAt is null || connection.TokenExpiresAt > DateTimeOffset.UtcNow.AddSeconds(60)))
            return connection.AccessTokenEncrypted!;

        if (!string.IsNullOrWhiteSpace(connection.RefreshTokenEncrypted))
        {
            var refreshToken = connection.RefreshTokenEncrypted!;
            if (_refreshedTokens.TryGetValue(refreshToken, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
                return cached.AccessToken;

            await _refreshLock.WaitAsync(ct);
            try
            {
                if (_refreshedTokens.TryGetValue(refreshToken, out cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
                    return cached.AccessToken;

                var refreshed = await RefreshUserTokenAsync(refreshToken, ct);
                _refreshedTokens[refreshToken] = (refreshed.AccessToken, refreshed.ExpiresAt);

                connection.AccessTokenEncrypted = refreshed.AccessToken;
                if (!string.IsNullOrWhiteSpace(refreshed.RefreshToken))
                    connection.RefreshTokenEncrypted = refreshed.RefreshToken;
                connection.TokenExpiresAt = refreshed.ExpiresAt;

                _logger.LogInformation("Lark access token đã refresh (hết hạn lúc {ExpiresAt:u}).", refreshed.ExpiresAt);
                return refreshed.AccessToken;
            }
            catch (LarkApiException ex)
            {
                _logger.LogWarning(ex, "Refresh token Lark thất bại — tạm dùng tenant_access_token của app.");
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        return await GetTenantAccessTokenAsync(ct);
    }

    private async Task<(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt)> RefreshUserTokenAsync(
        string refreshToken, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new
        {
            grant_type = "refresh_token",
            client_id = Settings.AppId,
            client_secret = Settings.AppSecret,
            refresh_token = refreshToken,
        });

        using var response = await _http.PostAsync(
            ApiUrl("authen/v2/oauth/token"),
            new StringContent(body, Encoding.UTF8, "application/json"),
            ct);
        var payload = await response.Content.ReadAsStringAsync(ct);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(payload);
        }
        catch (JsonException)
        {
            throw new LarkApiException($"Lark trả về dữ liệu không hợp lệ khi refresh token (HTTP {(int)response.StatusCode}).");
        }

        using (document)
        {
            var root = document.RootElement;
            if (!IsSuccessCode(root))
            {
                var error = root.TryGetProperty("error_description", out var descriptionElement) ? descriptionElement.GetString()
                    : root.TryGetProperty("error", out var errorElement) ? errorElement.GetString()
                    : root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString()
                    : payload;
                throw new LarkApiException($"Refresh token Lark thất bại: {error}");
            }

            var accessToken = root.TryGetProperty("access_token", out var accessElement) ? accessElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(accessToken))
                throw new LarkApiException("Lark không trả về access_token khi refresh.");

            var newRefreshToken = root.TryGetProperty("refresh_token", out var refreshElement) ? refreshElement.GetString() : null;
            var expiresIn = root.TryGetProperty("expires_in", out var expireElement) && expireElement.TryGetInt32(out var seconds)
                ? seconds
                : 7200;

            return (accessToken!, newRefreshToken, DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300)));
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

    public async Task<IReadOnlyList<LarkFileInfo>> ListFolderRecursiveAsync(Connection connection, string folderToken, int maxDepth, CancellationToken ct)
    {
        var results = new List<LarkFileInfo>();
        var pending = new Queue<(string Token, int Depth)>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        pending.Enqueue((folderToken, 0));

        while (pending.Count > 0)
        {
            var (token, depth) = pending.Dequeue();
            if (!visited.Add(token))
                continue;

            string? pageToken = null;
            do
            {
                var path = $"drive/v1/files?folder_token={Uri.EscapeDataString(token)}&page_size=200"
                           + (string.IsNullOrWhiteSpace(pageToken) ? string.Empty : $"&page_token={Uri.EscapeDataString(pageToken)}");
                var data = await CallAsync(connection, HttpMethod.Get, path, body: null, ct);

                if (data.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array)
                {
                    foreach (var file in files.EnumerateArray())
                    {
                        var type = file.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
                        var fileToken = file.TryGetProperty("token", out var tokenElement) ? tokenElement.GetString() : null;
                        var name = file.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;

                        if (type == "shortcut" && file.TryGetProperty("shortcut_info", out var shortcut))
                        {
                            type = shortcut.TryGetProperty("target_type", out var targetType) ? targetType.GetString() : type;
                            fileToken = shortcut.TryGetProperty("target_token", out var targetToken) ? targetToken.GetString() : fileToken;
                        }

                        if (string.IsNullOrWhiteSpace(fileToken) || string.IsNullOrWhiteSpace(type))
                            continue;

                        if (type == "folder")
                        {
                            if (depth + 1 <= maxDepth)
                                pending.Enqueue((fileToken!, depth + 1));
                            continue;
                        }

                        if (type is "bitable" or "sheet")
                            results.Add(new LarkFileInfo(fileToken!, name ?? fileToken!, type));
                    }
                }

                var hasMore = data.TryGetProperty("has_more", out var hasMoreElement) && hasMoreElement.ValueKind == JsonValueKind.True;
                pageToken = hasMore && data.TryGetProperty("next_page_token", out var nextElement) ? nextElement.GetString() : null;
            } while (!string.IsNullOrWhiteSpace(pageToken));
        }

        return results;
    }

    public async Task<LarkWikiNode> GetWikiNodeAsync(Connection connection, string wikiToken, CancellationToken ct)
    {
        var data = await CallAsync(connection, HttpMethod.Get,
            $"wiki/v2/spaces/get_node?token={Uri.EscapeDataString(wikiToken)}&obj_type=wiki", body: null, ct);
        if (!data.TryGetProperty("node", out var node))
            throw new LarkApiException("Lark: API wiki không trả về node.");
        var objToken = node.TryGetProperty("obj_token", out var tokenElement) ? tokenElement.GetString() : null;
        var objType = node.TryGetProperty("obj_type", out var typeElement) ? typeElement.GetString() : null;
        var title = node.TryGetProperty("title", out var titleElement) ? titleElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(objToken) || string.IsNullOrWhiteSpace(objType))
            throw new LarkApiException("Lark: node wiki không có tài liệu đi kèm.");
        return new LarkWikiNode(objToken!, objType!, title);
    }

    public async Task<IReadOnlyList<LarkTableInfo>> ListBitableTablesAsync(Connection connection, string appToken, CancellationToken ct)
    {
        var tables = new List<LarkTableInfo>();
        string? pageToken = null;
        do
        {
            var path = $"bitable/v1/apps/{Uri.EscapeDataString(appToken)}/tables?page_size=100"
                       + (string.IsNullOrWhiteSpace(pageToken) ? string.Empty : $"&page_token={Uri.EscapeDataString(pageToken)}");
            var data = await CallAsync(connection, HttpMethod.Get, path, body: null, ct);

            if (data.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var tableId = item.TryGetProperty("table_id", out var idElement) ? idElement.GetString() : null;
                    var name = item.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(tableId))
                        tables.Add(new LarkTableInfo(tableId!, name ?? tableId!));
                }
            }

            var hasMore = data.TryGetProperty("has_more", out var hasMoreElement) && hasMoreElement.ValueKind == JsonValueKind.True;
            pageToken = hasMore && data.TryGetProperty("page_token", out var nextElement) ? nextElement.GetString() : null;
        } while (!string.IsNullOrWhiteSpace(pageToken));

        return tables;
    }

    public async Task<string?> GetBitableAppNameAsync(Connection connection, string appToken, CancellationToken ct)
    {
        var data = await CallAsync(connection, HttpMethod.Get, $"bitable/v1/apps/{Uri.EscapeDataString(appToken)}", body: null, ct);
        return data.TryGetProperty("app", out var app) && app.TryGetProperty("name", out var nameElement)
            ? nameElement.GetString()
            : null;
    }

    public async Task<JsonElement> ListRecordsAsync(Connection connection, string appToken, string tableId, string? pageToken, int pageSize, CancellationToken ct)
    {
        var path = $"bitable/v1/apps/{Uri.EscapeDataString(appToken)}/tables/{Uri.EscapeDataString(tableId)}/records"
                   + $"?page_size={Math.Clamp(pageSize, 1, 500)}"
                   + (string.IsNullOrWhiteSpace(pageToken) ? string.Empty : $"&page_token={Uri.EscapeDataString(pageToken)}");
        return await CallAsync(connection, HttpMethod.Get, path, body: null, ct);
    }

    public async Task<IReadOnlyList<(string SheetId, string Title, int RowCount)>> ListSheetTabsAsync(Connection connection, string spreadsheetToken, CancellationToken ct)
    {
        var data = await CallAsync(
            connection,
            HttpMethod.Get,
            $"sheets/v3/spreadsheets/{Uri.EscapeDataString(spreadsheetToken)}/sheets/query",
            body: null,
            ct);

        var sheets = new List<(string, string, int)>();
        if (data.TryGetProperty("sheets", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var sheet in items.EnumerateArray())
            {
                var sheetId = sheet.TryGetProperty("sheet_id", out var idElement) ? idElement.GetString() : null;
                var title = sheet.TryGetProperty("title", out var titleElement) ? titleElement.GetString() : null;
                var rowCount = 0;
                if (sheet.TryGetProperty("grid_properties", out var grid) && grid.TryGetProperty("row_count", out var rowElement) && rowElement.TryGetInt32(out var rows))
                    rowCount = rows;

                if (!string.IsNullOrWhiteSpace(sheetId))
                    sheets.Add((sheetId!, title ?? sheetId!, rowCount));
            }
        }

        return sheets;
    }

    public async Task<JsonElement> ReadSheetRangeAsync(Connection connection, string spreadsheetToken, string range, CancellationToken ct)
        => await CallAsync(
            connection,
            HttpMethod.Get,
            $"sheets/v2/spreadsheets/{Uri.EscapeDataString(spreadsheetToken)}/values/{Uri.EscapeDataString(range)}",
            body: null,
            ct);

    private async Task<JsonElement> CallAsync(Connection connection, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var token = await GetAccessTokenAsync(connection, ct);

        using var request = new HttpRequestMessage(method, ApiUrl(path));
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _requestLogger.LogAsync(connection.Id, method.Method, path, null, null, $"Lỗi kết nối: {ex.Message}", false, (int)stopwatch.ElapsedMilliseconds);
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
                await _requestLogger.LogAsync(connection.Id, method.Method, path, statusCode, null, $"Dữ liệu trả về không hợp lệ: {Truncate(payload)}", false, (int)stopwatch.ElapsedMilliseconds);
                throw new LarkApiException($"Lark trả về dữ liệu không hợp lệ (HTTP {statusCode}): {Truncate(payload)}");
            }

            using (document)
            {
                var root = document.RootElement;
                var code = root.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : -1;
                if (code != 0)
                {
                    var message = root.TryGetProperty("msg", out var msgElement) ? msgElement.GetString() : null;
                    _logger.LogWarning("Lark API {Path} lỗi code {Code}: {Message}", path, code, message);
                    await _requestLogger.LogAsync(connection.Id, method.Method, path, statusCode, code.ToString(CultureInfo.InvariantCulture), message, false, (int)stopwatch.ElapsedMilliseconds);
                    throw new LarkApiException($"Lark API lỗi (code {code}): {message ?? "unknown"}");
                }

                await _requestLogger.LogAsync(connection.Id, method.Method, path, statusCode, "0", null, true, (int)stopwatch.ElapsedMilliseconds);

                if (!root.TryGetProperty("data", out var dataElement))
                {
                    using var empty = JsonDocument.Parse("{}");
                    return empty.RootElement.Clone();
                }

                return dataElement.Clone();
            }
        }
    }

    private static string Truncate(string value)
        => value.Length <= 300 ? value : value[..300] + "…";

    public void Dispose() => _http.Dispose();
}
