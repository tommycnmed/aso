using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AppCore.McpServer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace AppCore.McpServer.Tests;

public sealed record BackendCall(HttpMethod Method, string PathAndQuery, string? Authorization, string? Tenant, string? Body);

public sealed class FakeBackend : HttpMessageHandler
{
    public List<BackendCall> Calls { get; } = [];

    public Func<BackendCall, (HttpStatusCode Status, string Json)> Respond { get; set; } = _ => (HttpStatusCode.OK, Ok("{}"));

    public static string Ok(string dataJson) => $$"""{"success":true,"data":{{dataJson}}}""";

    public static string Fail(string message) => $$"""{"success":false,"errors":[{"errorCode":1,"description":"{{message}}"}]}""";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var call = new BackendCall(
            request.Method,
            request.RequestUri!.PathAndQuery,
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues("X-Tenant-ID", out var tenant) ? tenant.Single() : null,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
        Calls.Add(call);
        var (status, json) = Respond(call);
        return new HttpResponseMessage(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
    }
}

public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-User", out var user))
            return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new List<Claim> { new("preferred_username", user.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Tenant", out var tenant))
            claims.Add(new Claim("tenant_code", tenant.ToString()));
        var identity = new ClaimsIdentity(claims, Scheme);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme)));
    }
}

public sealed class McpServerLookupTenantFixture : McpServerFixture
{
    protected override string DefaultTenant => "";
}

public class McpServerFixture : WebApplicationFactory<Program>
{
    public FakeBackend Backend { get; } = new();

    protected virtual string DefaultTenant => "cn";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Auth:Authority", "http://localhost:5080/sso/realms/platform");
        builder.UseSetting("Auth:PublicUrl", "http://localhost:5080/mcp");
        builder.UseSetting("Frontend:BaseUrl", "http://localhost:5080");
        builder.UseSetting("Backend:DefaultTenant", DefaultTenant);
        builder.ConfigureServices(services =>
        {
            services.AddAuthentication(o =>
                {
                    o.DefaultAuthenticateScheme = TestAuthHandler.Scheme;
                    o.DefaultChallengeScheme = ModelContextProtocol.AspNetCore.Authentication.McpAuthenticationDefaults.AuthenticationScheme;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
            services.AddHttpClient<BackendClient>().ConfigurePrimaryHttpMessageHandler(() => Backend);
        });
    }

    public async Task<McpClient> ConnectAsync(string user = "an@congty.vn", string? tenant = null)
    {
        var http = CreateClient();
        http.DefaultRequestHeaders.Add("X-Test-User", user);
        if (tenant is not null)
            http.DefaultRequestHeaders.Add("X-Test-Tenant", tenant);
        http.DefaultRequestHeaders.Authorization = new("Bearer", "test-token");
        var transport = new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp") }, http, ownsHttpClient: false);
        return await McpClient.CreateAsync(transport);
    }
}
