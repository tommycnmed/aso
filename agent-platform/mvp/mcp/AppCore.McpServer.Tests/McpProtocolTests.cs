using System.Net;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AppCore.McpServer.Tests;

public sealed class McpProtocolTests : IClassFixture<McpServerFixture>
{
    private readonly McpServerFixture _fixture;

    public McpProtocolTests(McpServerFixture fixture)
    {
        _fixture = fixture;
        _fixture.Backend.Calls.Clear();
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Ok("{}"));
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    [Fact]
    public async Task Request_without_credentials_is_challenged_with_resource_metadata()
    {
        var http = _fixture.CreateClient();

        var response = await http.PostAsync("/mcp", new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"t","version":"1"}}}""",
            System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = string.Join(" ", response.Headers.WwwAuthenticate.Select(h => h.ToString()));
        Assert.Contains("resource_metadata", challenge);
        Assert.Empty(_fixture.Backend.Calls);
    }

    [Fact]
    public async Task Resource_metadata_points_to_the_authorization_server_without_duplicate_scopes()
    {
        var json = await _fixture.CreateClient().GetStringAsync("/.well-known/oauth-protected-resource/mcp");
        using var doc = JsonDocument.Parse(json);

        Assert.Equal("http://localhost:5080/sso/realms/platform", doc.RootElement.GetProperty("authorization_servers")[0].GetString());
        var scopes = doc.RootElement.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()).ToList();
        Assert.Equal(scopes.Distinct().Count(), scopes.Count);
    }

    [Fact]
    public async Task Health_endpoint_is_anonymous()
        => Assert.Equal(HttpStatusCode.OK, (await _fixture.CreateClient().GetAsync("/health")).StatusCode);

    private static readonly string[] ExpectedTools =
    [
        "whoami", "search_catalog", "describe_model", "run_query",
        "build_dashboard", "list_my_dashboards", "list_my_skills", "get_skill", "get_skill_file",
    ];

    [Fact]
    public async Task Server_exposes_all_tools_with_descriptions_and_correct_read_only_hints()
    {
        await using var client = await _fixture.ConnectAsync();

        var tools = await client.ListToolsAsync();

        Assert.Equal(ExpectedTools.Order(), tools.Select(t => t.Name).Order());
        Assert.All(tools, t => Assert.False(string.IsNullOrWhiteSpace(t.Description), $"{t.Name} thiếu mô tả"));
        var build = tools.Single(t => t.Name == "build_dashboard");
        Assert.False(build.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.All(tools.Where(t => t.Name != "build_dashboard"), t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint, $"{t.Name} phải chỉ đọc"));
    }

    [Fact]
    public async Task Tool_schemas_require_the_arguments_the_model_must_provide()
    {
        await using var client = await _fixture.ConnectAsync();
        var tools = (await client.ListToolsAsync()).ToDictionary(t => t.Name);

        string[] Required(string tool) => tools[tool].JsonSchema.TryGetProperty("required", out var r)
            ? r.EnumerateArray().Select(x => x.GetString()!).ToArray() : [];

        Assert.Equal(["spec"], Required("build_dashboard"));
        Assert.Equal(["modelId", "spec"], Required("run_query").Order());
        Assert.Equal(["modelId"], Required("describe_model"));
        Assert.Equal(["code", "path"], Required("get_skill_file").Order());
        Assert.Empty(Required("search_catalog"));
        Assert.Empty(Required("whoami"));
    }

    [Fact]
    public async Task Run_query_description_documents_the_query_language_the_model_needs()
    {
        await using var client = await _fixture.ConnectAsync();
        var description = (await client.ListToolsAsync()).Single(t => t.Name == "run_query").Description!;

        foreach (var term in new[] { "measures", "dimensions", "filters", "relative", "this_month", "last_month", "comparison", "previous_period", "1000" })
            Assert.Contains(term, description);
    }

    [Fact]
    public async Task Build_dashboard_prompt_is_listed_and_embeds_the_users_request()
    {
        await using var client = await _fixture.ConnectAsync();

        var prompts = await client.ListPromptsAsync();
        Assert.Contains(prompts, p => p.Name == "build-dashboard");

        var result = await client.GetPromptAsync("build-dashboard", new Dictionary<string, object?> { ["request"] = "tổng doanh thu tháng này so với tháng trước kèm nhận định" });
        var text = string.Concat(result.Messages.Select(m => (m.Content as TextContentBlock)?.Text));
        Assert.Contains("tổng doanh thu tháng này so với tháng trước kèm nhận định", text);
        foreach (var step in new[] { "whoami", "search_catalog", "describe_model", "run_query", "build_dashboard" })
            Assert.Contains(step, text);
    }

    [Fact]
    public async Task Whoami_forwards_the_users_token_and_configured_tenant_to_the_backend()
    {
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Ok("""{"email":"an@congty.vn","departments":["MARKETING"]}"""));
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("whoami");

        Assert.NotEqual(true, result.IsError);
        Assert.Contains("MARKETING", Text(result));
        var call = Assert.Single(_fixture.Backend.Calls);
        Assert.Equal((HttpMethod.Get, "/api/mcp/me"), (call.Method, call.PathAndQuery));
        Assert.Equal("Bearer test-token", call.Authorization);
        Assert.Equal("cn", call.Tenant);
    }

    [Fact]
    public async Task Tenant_claim_in_the_token_overrides_the_default_tenant()
    {
        await using var client = await _fixture.ConnectAsync(tenant: "abc");

        await client.CallToolAsync("whoami");

        Assert.Equal("abc", Assert.Single(_fixture.Backend.Calls).Tenant);
    }

    [Fact]
    public async Task Search_catalog_escapes_the_query_and_omits_it_when_blank()
    {
        await using var client = await _fixture.ConnectAsync();

        await client.CallToolAsync("search_catalog", new Dictionary<string, object?> { ["query"] = "doanh thu & lợi nhuận?" });
        await client.CallToolAsync("search_catalog");

        Assert.Equal(["/api/mcp/catalog?q=doanh%20thu%20%26%20l%E1%BB%A3i%20nhu%E1%BA%ADn%3F", "/api/mcp/catalog"],
            _fixture.Backend.Calls.Select(c => c.PathAndQuery));
    }

    [Fact]
    public async Task Run_query_forwards_the_spec_untouched_to_the_models_query_endpoint()
    {
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Ok("""{"columns":[],"rows":[[400]]}"""));
        var model = Guid.NewGuid();
        var spec = JsonDocument.Parse("""{"measures":[{"metric":"revenue"}],"filters":[{"field":"d","op":"relative","value":"this_month"}]}""").RootElement;
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("run_query", new Dictionary<string, object?> { ["modelId"] = model.ToString(), ["spec"] = spec });

        Assert.NotEqual(true, result.IsError);
        var call = Assert.Single(_fixture.Backend.Calls);
        Assert.Equal((HttpMethod.Post, $"/api/mcp/models/{model}/query"), (call.Method, call.PathAndQuery));
        Assert.Equal(JsonSerializer.Serialize(spec), JsonSerializer.Serialize(JsonDocument.Parse(call.Body!).RootElement));
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    public async Task Invalid_model_id_is_rejected_before_any_backend_call(string modelId)
    {
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("describe_model", new Dictionary<string, object?> { ["modelId"] = modelId });

        Assert.True(result.IsError);
        Assert.Contains("GUID", Text(result));
        Assert.Empty(_fixture.Backend.Calls);
    }

    [Fact]
    public async Task Run_query_rejects_a_spec_that_is_not_an_object()
    {
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("run_query", new Dictionary<string, object?>
        {
            ["modelId"] = Guid.NewGuid().ToString(), ["spec"] = JsonDocument.Parse("[1,2]").RootElement,
        });

        Assert.True(result.IsError);
        Assert.Contains("đối tượng JSON", Text(result));
        Assert.Empty(_fixture.Backend.Calls);
    }

    [Fact]
    public async Task Build_dashboard_returns_a_link_built_from_the_frontend_base_url()
    {
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Ok("""{"id":"11111111-1111-1111-1111-111111111111","slug":"ai-abc123","appCode":"ai-u-xyz","title":"T","warnings":[]}"""));
        var spec = JsonDocument.Parse("""{"title":"T","items":[{"type":"insight","text":"ok"}]}""").RootElement;
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("build_dashboard", new Dictionary<string, object?> { ["spec"] = spec });

        Assert.NotEqual(true, result.IsError);
        using var json = JsonDocument.Parse(Text(result));
        Assert.Equal("http://localhost:5080/d/ai-abc123?app=ai-u-xyz", json.RootElement.GetProperty("url").GetString());
        var call = Assert.Single(_fixture.Backend.Calls);
        Assert.Equal((HttpMethod.Post, "/api/mcp/dashboards"), (call.Method, call.PathAndQuery));
    }

    [Fact]
    public async Task Backend_validation_errors_reach_the_model_so_it_can_fix_the_spec()
    {
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Fail("items[1]: không tìm thấy trường khong_co."));
        var spec = JsonDocument.Parse("""{"title":"T","items":[]}""").RootElement;
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("build_dashboard", new Dictionary<string, object?> { ["spec"] = spec });

        Assert.True(result.IsError);
        Assert.Contains("items[1]", Text(result));
        Assert.Contains("khong_co", Text(result));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "hết hạn")]
    [InlineData(HttpStatusCode.Forbidden, "không có quyền")]
    [InlineData(HttpStatusCode.InternalServerError, "500")]
    public async Task Backend_http_failures_become_readable_tool_errors(HttpStatusCode status, string expected)
    {
        _fixture.Backend.Respond = _ => (status, "<html>boom</html>");
        await using var client = await _fixture.ConnectAsync();

        var result = await client.CallToolAsync("whoami");

        Assert.True(result.IsError);
        Assert.Contains(expected, Text(result));
        Assert.DoesNotContain("boom", Text(result));
    }

    [Fact]
    public async Task Skill_tools_call_the_mine_endpoints_and_validate_codes()
    {
        _fixture.Backend.Respond = _ => (HttpStatusCode.OK, FakeBackend.Ok("""[{"code":"bao-cao-tuan"}]"""));
        await using var client = await _fixture.ConnectAsync();

        await client.CallToolAsync("list_my_skills");
        await client.CallToolAsync("get_skill", new Dictionary<string, object?> { ["code"] = "bao-cao-tuan" });
        await client.CallToolAsync("get_skill_file", new Dictionary<string, object?> { ["code"] = "bao-cao-tuan", ["path"] = "references/mẫu.md" });
        var bad = await client.CallToolAsync("get_skill", new Dictionary<string, object?> { ["code"] = "../admin" });

        Assert.Equal(
            ["/api/skills/mine", "/api/skills/mine/bao-cao-tuan?channel=mcp", "/api/skills/mine/bao-cao-tuan/files?path=references%2Fm%E1%BA%ABu.md"],
            _fixture.Backend.Calls.Select(c => c.PathAndQuery));
        Assert.True(bad.IsError);
        Assert.Equal(3, _fixture.Backend.Calls.Count);
    }
}
