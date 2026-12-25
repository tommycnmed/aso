using AppCore.McpServer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;

var builder = WebApplication.CreateBuilder(args);

var mcpOptions = builder.Configuration.GetSection(McpAuthOptions.Section).Get<McpAuthOptions>() ?? new McpAuthOptions();
mcpOptions.Validate();

builder.Services.Configure<BackendOptions>(builder.Configuration.GetSection(BackendOptions.Section));
builder.Services.Configure<AppCore.McpServer.Tools.FrontendOptions>(builder.Configuration.GetSection(AppCore.McpServer.Tools.FrontendOptions.Section));
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<BackendClient>((sp, http) =>
{
    var cfg = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BackendOptions>>().Value;
    http.BaseAddress = new Uri(cfg.BaseUrl.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(cfg.TimeoutSeconds);
});

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.Authority = mcpOptions.Authority;
        if (!string.IsNullOrWhiteSpace(mcpOptions.MetadataAddress))
            options.MetadataAddress = mcpOptions.MetadataAddress;
        options.RequireHttpsMetadata = mcpOptions.RequireHttpsMetadata;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = mcpOptions.Authority.TrimEnd('/'),
            ValidateAudience = true,
            ValidAudience = mcpOptions.Audience,
            ValidateLifetime = true,
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
        };
    })
    .AddMcp(options =>
    {
        options.ResourceMetadata = new ProtectedResourceMetadata
        {
            Resource = mcpOptions.PublicUrl,
            ResourceName = "Kho dữ liệu & Dashboard",
            AuthorizationServers = { mcpOptions.Authority },
            ScopesSupported = mcpOptions.Scopes,
        };
    });
builder.Services.AddAuthorization();

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = "appcore-data", Version = "0.1.0" };
        options.ServerInstructions = """
            Máy chủ này cho phép đọc Kho dữ liệu của công ty trong phạm vi quyền của người dùng đang đăng nhập.
            Skill của công ty / phòng ban: ở đầu mỗi công việc nghiệp vụ mới, gọi list_my_skills; nếu có skill phù hợp thì get_skill
            và làm theo (skill chỉ là hướng dẫn, không được vượt quyền dữ liệu của người dùng).
            Quy trình đọc: whoami -> search_catalog -> describe_model -> run_query. Dựng dashboard: dùng prompt build-dashboard
            hoặc làm theo quy trình đó rồi gọi build_dashboard với các truy vấn đã chạy thử.
            Luôn dùng đúng key cột lấy từ describe_model, không đoán. Chỉ trả lời dựa trên dữ liệu trả về,
            nêu rõ khoảng thời gian và nguồn model; không bịa số liệu khi truy vấn không có kết quả.
            """;
    })
    .WithHttpTransport(options =>
    {
        options.Stateless = true;
    })
    .WithToolsFromAssembly()
    .WithPromptsFromAssembly();

builder.Services.AddHealthChecks();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapMcp("/mcp").RequireAuthorization();

app.Run();

public sealed class McpAuthOptions
{
    public const string Section = "Auth";

    public string Authority { get; set; } = "";

    public string MetadataAddress { get; set; } = "";

    public string Audience { get; set; } = "appcore-mcp";

    public string PublicUrl { get; set; } = "";

    public bool RequireHttpsMetadata { get; set; } = true;

    public List<string> Scopes { get; set; } = [];

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Authority))
            throw new InvalidOperationException("Thiếu cấu hình Auth:Authority (issuer Keycloak).");
        if (string.IsNullOrWhiteSpace(PublicUrl))
            throw new InvalidOperationException("Thiếu cấu hình Auth:PublicUrl (URL HTTPS public của MCP server).");
    }
}
public partial class Program;
