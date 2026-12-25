using System.Net;

namespace AppCore.McpServer.Tests;

public sealed class TenantLookupTests : IClassFixture<McpServerLookupTenantFixture>
{
    private readonly McpServerLookupTenantFixture _fixture;

    public TenantLookupTests(McpServerLookupTenantFixture fixture)
    {
        _fixture = fixture;
        _fixture.Backend.Calls.Clear();
    }

    [Fact]
    public async Task Tenant_is_looked_up_from_the_users_profile_and_cached()
    {
        _fixture.Backend.Respond = call => call.PathAndQuery == "/api/users/me"
            ? (HttpStatusCode.OK, FakeBackend.Ok("""{"email":"lookup@congty.vn","tenantCode":"CNMED"}"""))
            : (HttpStatusCode.OK, FakeBackend.Ok("{}"));
        await using var client = await _fixture.ConnectAsync(user: "lookup@congty.vn");

        await client.CallToolAsync("whoami");
        await client.CallToolAsync("whoami");

        var lookups = _fixture.Backend.Calls.Where(c => c.PathAndQuery == "/api/users/me").ToList();
        var lookup = Assert.Single(lookups);
        Assert.Null(lookup.Tenant);
        Assert.Equal("Bearer test-token", lookup.Authorization);
        var tools = _fixture.Backend.Calls.Where(c => c.PathAndQuery == "/api/mcp/me").ToList();
        Assert.Equal(2, tools.Count);
        Assert.All(tools, c => Assert.Equal("CNMED", c.Tenant));
    }

    [Fact]
    public async Task Failed_lookup_sends_no_tenant_and_is_not_cached()
    {
        _fixture.Backend.Respond = call => call.PathAndQuery == "/api/users/me"
            ? (HttpStatusCode.OK, FakeBackend.Fail("Không tìm thấy hồ sơ người dùng."))
            : (HttpStatusCode.OK, FakeBackend.Ok("{}"));
        await using var client = await _fixture.ConnectAsync(user: "nobody@congty.vn");

        await client.CallToolAsync("whoami");
        await client.CallToolAsync("whoami");

        Assert.Equal(2, _fixture.Backend.Calls.Count(c => c.PathAndQuery == "/api/users/me"));
        Assert.All(_fixture.Backend.Calls.Where(c => c.PathAndQuery == "/api/mcp/me"), c => Assert.Null(c.Tenant));
    }
}
