using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;
using ModelContextProtocol;

namespace AppCore.McpServer;

public sealed class BackendOptions
{
    public const string Section = "Backend";

    public string BaseUrl { get; set; } = "http://localhost:8080";

    public string? DefaultTenant { get; set; }

    public string TenantClaim { get; set; } = "tenant_code";

    public int TimeoutSeconds { get; set; } = 60;
}

public sealed class BackendClient(
    HttpClient http,
    IHttpContextAccessor accessor,
    Microsoft.Extensions.Options.IOptions<BackendOptions> options,
    IMemoryCache cache)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan TenantCacheDuration = TimeSpan.FromMinutes(10);

    public Task<JsonNode> GetAsync(string path, CancellationToken ct) => SendAsync(HttpMethod.Get, path, null, ct);

    public Task<JsonNode> PostAsync(string path, JsonNode body, CancellationToken ct) => SendAsync(HttpMethod.Post, path, body, ct);

    private async Task<JsonNode> SendAsync(HttpMethod method, string path, JsonNode? body, CancellationToken ct)
    {
        var context = accessor.HttpContext ?? throw new McpException("Không có ngữ cảnh HTTP.");
        var auth = context.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(auth, out var header) || header.Scheme != "Bearer" || string.IsNullOrEmpty(header.Parameter))
            throw new McpException("Chưa đăng nhập.");

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = header;
        if (await ResolveTenantAsync(context, header, ct) is { } tenant)
            request.Headers.Add("X-Tenant-ID", tenant);
        if (body is not null)
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new McpException("Không kết nối được máy chủ dữ liệu, vui lòng thử lại sau.");
        }

        using (response)
        {
            if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized)
                throw new McpException("Phiên đăng nhập đã hết hạn, vui lòng kết nối lại.");
            if (response.StatusCode is System.Net.HttpStatusCode.Forbidden)
                throw new McpException("Bạn không có quyền thực hiện thao tác này.");

            var text = await response.Content.ReadAsStringAsync(ct);
            JsonNode? root = null;
            try { root = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text); }
            catch (JsonException) {}

            if (root is not JsonObject obj)
                throw new McpException($"Máy chủ dữ liệu trả về lỗi {(int)response.StatusCode}.");

            if (obj["success"]?.GetValue<bool>() != true)
                throw new McpException(DescribeErrors(obj["errors"]));

            return obj["data"] ?? new JsonObject();
        }
    }

    private static string DescribeErrors(JsonNode? errors)
    {
        if (errors is JsonArray list)
        {
            var messages = list.OfType<JsonObject>()
                .Select(e => e["description"]?.GetValue<string>())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .ToList();
            if (messages.Count > 0)
                return string.Join(" ", messages);
        }
        return "Yêu cầu không thành công.";
    }

    private async Task<string?> ResolveTenantAsync(HttpContext context, AuthenticationHeaderValue auth, CancellationToken ct)
    {
        var cfg = options.Value;
        var fromToken = context.User.FindFirst(cfg.TenantClaim)?.Value;
        if (!string.IsNullOrWhiteSpace(fromToken))
            return fromToken;
        if (!string.IsNullOrWhiteSpace(cfg.DefaultTenant))
            return cfg.DefaultTenant;

        var subject = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst("preferred_username")?.Value
            ?? context.User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(subject))
            return null;

        var cacheKey = $"mcp-tenant:{subject}";
        if (cache.TryGetValue(cacheKey, out string? cached))
            return cached;

        var tenant = await LookupTenantAsync(auth, ct);
        if (!string.IsNullOrWhiteSpace(tenant))
            cache.Set(cacheKey, tenant, TenantCacheDuration);
        return tenant;
    }

    private async Task<string?> LookupTenantAsync(AuthenticationHeaderValue auth, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        request.Headers.Authorization = auth;
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;
            var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
            if (root?["success"]?.GetValue<bool>() != true)
                return null;
            return root["data"]?["tenantCode"]?.GetValue<string>();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
