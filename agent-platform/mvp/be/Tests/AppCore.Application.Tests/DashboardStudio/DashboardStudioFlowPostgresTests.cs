using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DashboardStudio.Apps;
using AppCore.Application.Features.DashboardStudio.Assets;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Viewer;
using AppCore.Application.Features.Forms;
using AppCore.Application.Features.Mcp;
using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Metrics;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Tests.DataStudio;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Infrastructure.Persistence.Contexts;
using AppCore.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class DashboardStudioFlowPostgresTests : IAsyncLifetime
{
    private sealed class FakeTenant(string tenantId) : ITenantContext
    {
        public string? TenantId { get; private set; } = tenantId;
        public string? TenantCode => "IT";
        public void SetTenant(string? tenantId, string? tenantCode) => TenantId = tenantId;
        public void Clear() => TenantId = null;
    }

    private sealed class FakeUser : IAuthenticatedUserService
    {
        public List<string> Roles { get; set; } = ["tenant_admin"];
        public string UserId { get; } = Guid.NewGuid().ToString();
        public string UserName => "integration-test";
        public Task<List<string>> GetUserRoles() => Task.FromResult(Roles.ToList());
    }

    public class UserServiceProxy : DispatchProxy
    {
        public User? Current { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod?.Name == nameof(IUserService.GetCurrentUserAsync)
                ? Task.FromResult(Current is null ? BaseResult<User>.Failure(new Error(ErrorCode.NotFound, "none")) : BaseResult<User>.Ok(Current))
                : throw new NotSupportedException(targetMethod?.Name);
    }

    private sealed class FakeCache : ICacheService
    {
        private readonly ConcurrentDictionary<string, object?> _items = new();
        public T? Get<T>(string key) => _items.TryGetValue(key, out var v) ? (T?)v : default;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult(Get<T>(key));
        public void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) => _items[key] = value;
        public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) { Set(key, value); return Task.CompletedTask; }
        public void Remove(string key) => _items.TryRemove(key, out _);
        public Task RemoveAsync(string key) { Remove(key); return Task.CompletedTask; }
        public void RemoveByPrefix(string prefixKey) { foreach (var k in _items.Keys.Where(k => k.StartsWith(prefixKey))) Remove(k); }
        public Task RemoveByPrefixAsync(string prefixKey) { RemoveByPrefix(prefixKey); return Task.CompletedTask; }
        public bool Exists(string key) => _items.ContainsKey(key);
        public Task<bool> ExistsAsync(string key) => Task.FromResult(Exists(key));
        public Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration) => Task.FromResult(true);
        public Task ReleaseLockAsync(string key) => Task.CompletedTask;
    }

    private readonly string _tenant = "it-" + Guid.NewGuid().ToString("N")[..12];
    private readonly Guid _datasetId = Guid.NewGuid();
    private FakeTenant _tenantContext = null!;
    private FakeUser _user = null!;
    private IUserService _userService = null!;
    private UserServiceProxy _userProxy = null!;
    private ApplicationDbContext _db = null!;
    private ApplicationUnitOfWork _uow = null!;
    private ModelQueryService _queryService = null!;

    public async Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        _tenantContext = new FakeTenant(_tenant);
        _user = new FakeUser();
        _userService = DispatchProxy.Create<IUserService, UserServiceProxy>();
        _userProxy = (UserServiceProxy)(object)_userService;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        _db = new ApplicationDbContext(options, _user, _tenantContext);
        _uow = new ApplicationUnitOfWork(_db, _tenantContext);
        _queryService = new ModelQueryService(_uow, new ModelQueryExecutor(_db), new FakeCache(), _tenantContext, NullLogger<ModelQueryService>.Instance);

        await _uow.Repository<DataDataset>().AddAsync(new DataDataset
        {
            Id = _datasetId, ConnectionId = Guid.Empty, Code = "orders", Name = "Đơn hàng", Kind = "lark_table",
        });
        await _uow.SaveChangesAsync();

        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        var rows = new[] { ("A1", "TikTok", 100), ("A2", "Shopee", 250), ("A3", "TikTok", 50) };
        foreach (var (code, channel, amount) in rows)
        {
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                """, connection);
            cmd.Parameters.AddWithValue("d", _datasetId);
            cmd.Parameters.AddWithValue("c", Guid.Empty);
            cmd.Parameters.AddWithValue("e", code);
            cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(new { ma = code, kenh = channel, tien = amount, ngay = "2026-10-01" }));
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[] { "raw_ingest_records", "data_datasets", "dh_dataset_fields", "dh_data_models", "dh_data_model_versions",
                     "dh_data_model_fields", "dh_metrics", "dh_dependencies", "db_widgets", "db_apps", "db_app_roles", "db_app_role_members", "db_app_role_page_perms",
                     "db_menu_nodes", "fm_forms", "fm_form_versions", "connections", "db_dashboards", "db_dashboard_items", "db_dashboard_filters", "db_dashboard_versions", "db_assets",
                     "user_department_memberships", "ai_commentary_tasks", "ai_commentary_plans", "ai_widget_commentaries", "ai_provider_connections" })
        {
            await using var cmd = new NpgsqlCommand(table == "user_department_memberships"
                ? $"DELETE FROM {table} WHERE user_id = @u"
                : $"DELETE FROM {table} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            cmd.Parameters.AddWithValue("u", ViewerId);
            await cmd.ExecuteNonQueryAsync();
        }
        await _db.DisposeAsync();
    }

    private static readonly Guid ViewerId = Guid.NewGuid();

    private static T Ok<T>(BaseResult<T> result)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
        return result.Data;
    }

    private static string Fail(BaseResult result)
    {
        Assert.False(result.Success);
        return string.Join(" ", result.Errors.Select(e => e.Description));
    }

    private async Task<Guid> PublishedModelAsync()
    {
        Ok(await new SaveDatasetFieldsHandler(_uow).Handle(new SaveDatasetFieldsCommand
        {
            DatasetId = _datasetId,
            Fields =
            [
                new() { Key = "ma", JsonPath = "$.ma", Label = "Mã", DataType = "text" },
                new() { Key = "kenh", JsonPath = "$.kenh", Label = "Kênh", DataType = "text" },
                new() { Key = "tien", JsonPath = "$.tien", Label = "Tiền", DataType = "money" },
                new() { Key = "ngay", JsonPath = "$.ngay", Label = "Ngày", DataType = "date" },
            ],
        }, default));
        var model = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand
        {
            Code = "orders_m",
            Name = "Đơn hàng",
            Definition = new DataModelDefinition
            {
                Sources = [new() { Alias = "o", DatasetId = _datasetId }],
                Output =
                [
                    new() { Key = "o.ngay", Role = "time" },
                    new() { Key = "o.kenh", Role = "dimension" },
                    new() { Key = "o.ma", Role = "id" },
                    new() { Key = "o.tien", Role = "measure" },
                ],
            },
        }, default));
        Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default));
        return model.Id;
    }

    [PostgresFact]
    public async Task Mcp_build_dashboard_is_private_to_its_owner_and_text_is_inert()
    {
        var modelId = await PublishedModelAsync();
        var owner = new User { Id = Guid.NewGuid(), Email = "owner@x", FullName = "Chủ sở hữu", DepartmentCode = "SALES_CS" };
        var colleague = new User { Id = Guid.NewGuid(), Email = "peer@x", FullName = "Đồng nghiệp", DepartmentCode = "SALES_CS" };
        _user.Roles = ["TenantUser"];
        _userProxy.Current = owner;

        var build = new McpBuildDashboardHandler(_userService, _user, _uow, _queryService);
        var spec = new McpBuildDashboardCommand
        {
            Title = "Doanh thu tháng này",
            Items =
            [
                new() { Type = "kpi", Title = "Tổng doanh thu", ModelId = modelId, Query = new() { Measures = [new() { Field = "o.tien" }] } },
                new() { Type = "line", Title = "Theo ngày", ModelId = modelId, Query = new()
                    { Dimensions = [new() { Field = "o.ngay", Grain = "day" }], Measures = [new() { Field = "o.tien" }] } },
                new() { Type = "bar", Title = "Theo kênh", ModelId = modelId, Query = new()
                    { Dimensions = [new() { Field = "o.kenh" }], Measures = [new() { Field = "o.tien" }] } },
                new() { Type = "insight", Text = "Doanh thu tăng <script>alert(1)</script>\nTikTok dẫn đầu." },
            ],
        };

        var widgetsBefore = await _db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM db_widgets WHERE tenant_id = {0}", _tenant).SingleAsync();
        var bad = spec with { Items = [spec.Items[0], new() { Type = "bar", ModelId = modelId, Query = new()
            { Dimensions = [new() { Field = "khong_co" }], Measures = [new() { Field = "o.tien" }] } }] };
        Assert.Contains("items[1]", Fail(await build.Handle(bad, default)));
        Assert.Equal(widgetsBefore, await _db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM db_widgets WHERE tenant_id = {0}", _tenant).SingleAsync());
        Assert.Empty(Ok(await new McpListDashboardsHandler(_userService, _user, _uow).Handle(new McpListDashboardsQuery(), default)));

        var built = Ok(await build.Handle(spec, default));
        Assert.StartsWith("ai-", built.Slug);
        Assert.Equal(McpDashboardRules.PersonalAppCode(owner.Id), built.AppCode);
        var listed = Ok(await new McpListDashboardsHandler(_userService, _user, _uow).Handle(new McpListDashboardsQuery(), default)).Single();
        Assert.Equal(built.Slug, listed.Slug);

        var second = Ok(await build.Handle(spec with { Title = "Bản thứ hai" }, default));
        Assert.Equal(built.AppCode, second.AppCode);
        var menu = Ok(await new GetMyAppMenuHandler(_uow, _userService, _user).Handle(new GetMyAppMenuQuery(built.AppCode), default));
        Assert.Equal(["Doanh thu tháng này", "Bản thứ hai"], menu.Select(n => n.Title));

        var view = new GetViewerDashboardHandler(_uow, _userService, _user);
        var shown = Ok(await view.Handle(new GetViewerDashboardQuery(built.Slug, built.AppCode), default));
        Assert.Equal(4, shown.Draft.Items.Count);
        var html = shown.Draft.Items.Single(i => i.ElementType == "rich_text").Config!.Value.GetProperty("html").GetString();
        Assert.Equal("<p>Doanh thu tăng &lt;script&gt;alert(1)&lt;/script&gt;</p><p>TikTok dẫn đầu.</p>", html);
        var kpi = shown.Draft.Items.First(i => i.Type == "widget");
        var itemData = new ViewerItemDataHandler(_uow, _userService, _user, _queryService);
        var total = Ok(await itemData.Handle(new ViewerItemDataCommand { Slug = built.Slug, ItemId = kpi.Id, App = built.AppCode }, default));
        Assert.Equal(400m, Convert.ToDecimal(total.Rows.Single()[0]));

        _userProxy.Current = colleague;
        Assert.Equal(ErrorCode.NoPermission, (await view.Handle(new GetViewerDashboardQuery(built.Slug, built.AppCode), default)).Errors.Single().ErrorCode);
        Assert.Equal(ErrorCode.NoPermission, (await view.Handle(new GetViewerDashboardQuery(built.Slug, null), default)).Errors.Single().ErrorCode);
        Assert.False((await itemData.Handle(new ViewerItemDataCommand { Slug = built.Slug, ItemId = kpi.Id }, default)).Success);
        Assert.DoesNotContain(Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default)).SelectMany(g => g.Apps),
            a => a.Code == built.AppCode);
        Assert.Empty(Ok(await new McpListDashboardsHandler(_userService, _user, _uow).Handle(new McpListDashboardsQuery(), default)));

        _user.Roles = ["TenantAdmin"];
        Assert.True((await view.Handle(new GetViewerDashboardQuery(built.Slug, built.AppCode), default)).Success);
    }

    [PostgresFact]
    public async Task Widget_library_flow()
    {
        var modelId = await PublishedModelAsync();
        var bar = new QuerySpec { Dimensions = [new() { Field = "o.kenh" }], Measures = [new() { Field = "o.tien" }] };

        var valid = Ok(await new ValidateWidgetHandler(_uow, _queryService).Handle(new ValidateWidgetCommand
        {
            WidgetType = "bar", ModelId = modelId, Query = bar,
        }, default));
        Assert.True(valid.IsValid, string.Join("; ", valid.Issues));
        Assert.Equal(["o.kenh", "o.tien"], valid.Columns.Select(c => c.Key));
        var invalid = Ok(await new ValidateWidgetHandler(_uow, _queryService).Handle(new ValidateWidgetCommand
        {
            WidgetType = "pie", ModelId = modelId, Query = bar with { Measures = [new() { Field = "o.tien" }, new() { Field = "o.ma", Agg = "count" }] },
        }, default));
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Issues, i => i.Contains("đúng 1 chỉ số"));

        var draftModel = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand { Code = "draft_m", Name = "Nháp" }, default));
        Assert.Contains("chưa được xuất bản", Fail(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "x", Name = "X", WidgetType = "kpi", ModelId = draftModel.Id, Query = new() { Measures = [new() { Field = "o.tien" }] },
        }, default)));

        var created = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "doanh_thu_kenh",
            Name = "Doanh thu theo kênh",
            WidgetType = "bar",
            ModelId = modelId,
            Query = bar,
            Visual = JsonSerializer.SerializeToElement(new { title = "Doanh thu", legend = "bottom" }),
            Tags = ["sales", "kênh"],
        }, default));
        Assert.Equal("draft", created.Status);
        Assert.Equal(1, created.Version);
        Assert.Equal("Đơn hàng", created.ModelName);
        Assert.Equal("Doanh thu", created.Visual!.Value.GetProperty("title").GetString());
        var dep = await _db.DataDependencies.AsNoTracking().SingleAsync(d => d.SourceId == created.Id);
        Assert.Equal(("model", modelId), (dep.TargetType, dep.TargetId));
        Assert.Equal(["o.kenh", "o.tien"], dep.Fields);

        Assert.Contains("đã tồn tại", Fail(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "doanh_thu_kenh", Name = "Trùng", WidgetType = "bar", ModelId = modelId, Query = bar,
        }, default)));
        Assert.Contains("chỉ số", Fail(await new UpdateWidgetHandler(_uow, _queryService).Handle(new UpdateWidgetCommand
        {
            Id = created.Id, Code = "doanh_thu_kenh", Name = "Sai", WidgetType = "bar", ModelId = modelId, Query = bar with { Measures = [] },
        }, default)));

        var model = await _db.DataModels.AsNoTracking().SingleAsync(m => m.Id == modelId);
        var definition = DataModelDefinition.Parse(model.DraftDefinitionJson);
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand
        {
            Id = modelId, Definition = definition with { Output = definition.Output.Where(o => o.Key != "o.tien").ToList() },
        }, default));
        var impact = Ok(await new GetDataModelImpactHandler(_uow, _tenantContext).Handle(new GetDataModelImpactQuery(modelId), default));
        Assert.False(impact.CanPublish);
        Assert.Equal(["o.tien"], impact.Dependents.Single().Fields);
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand { Id = modelId, Definition = definition }, default));

        var updated = Ok(await new UpdateWidgetHandler(_uow, _queryService).Handle(new UpdateWidgetCommand
        {
            Id = created.Id, Code = "doanh_thu_kenh", Name = "Doanh thu theo ngày", WidgetType = "line", ModelId = modelId,
            Query = new() { Dimensions = [new() { Field = "o.ngay", Grain = "day" }], Measures = [new() { Field = "o.ma", Agg = "count" }] },
            Tags = ["sales"],
        }, default));
        Assert.Equal(2, updated.Version);
        Assert.Equal("line", updated.WidgetType);
        Assert.Equal(["o.ngay", "o.ma"], (await _db.DataDependencies.AsNoTracking().SingleAsync(d => d.SourceId == created.Id)).Fields);

        var copy1 = Ok(await new DuplicateWidgetHandler(_uow).Handle(new DuplicateWidgetCommand(created.Id), default));
        var copy2 = Ok(await new DuplicateWidgetHandler(_uow).Handle(new DuplicateWidgetCommand(created.Id), default));
        Assert.Equal("doanh_thu_kenh_copy", copy1.Code);
        Assert.Equal("doanh_thu_kenh_copy2", copy2.Code);
        Assert.Equal(updated.Query!.Dimensions.Single().Grain, copy1.Query!.Dimensions.Single().Grain);

        Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "gioi_thieu", Name = "Giới thiệu", WidgetType = "html",
            Visual = JsonSerializer.SerializeToElement(new { template = "<b>Xin chào</b>" }),
        }, default));

        var lines = await new GetWidgetsHandler(_uow).Handle(new GetWidgetsQuery { WidgetType = "line" }, default);
        Assert.Equal(3, lines.Data!.Count());
        var tagged = await new GetWidgetsHandler(_uow).Handle(new GetWidgetsQuery { Tag = "sales" }, default);
        Assert.Equal(3, tagged.Data!.Count());
        var byModel = await new GetWidgetsHandler(_uow).Handle(new GetWidgetsQuery { ModelId = modelId }, default);
        Assert.Equal(3, byModel.Data!.Count());

        await _uow.Repository<DataDependency>().AddAsync(new DataDependency
        {
            Id = Guid.NewGuid(), SourceType = "dashboard", SourceId = Guid.NewGuid(), TargetType = "widget", TargetId = created.Id,
        });
        await _uow.SaveChangesAsync();
        Assert.Equal(1, Ok(await new GetWidgetHandler(_uow).Handle(new GetWidgetQuery(created.Id), default)).UsageCount);
        Assert.Contains("đang được dùng", Fail(await new ChangeWidgetStatusHandler(_uow).Handle(new ChangeWidgetStatusCommand { Id = created.Id, Status = "archived" }, default)));
        Assert.Contains("1 dashboard", Fail(await new DeleteWidgetHandler(_uow, _user).Handle(new DeleteWidgetCommand(created.Id), default)));
        Assert.Equal("published", Ok(await new ChangeWidgetStatusHandler(_uow).Handle(new ChangeWidgetStatusCommand { Id = created.Id, Status = "published" }, default)).Status);

        Assert.True((await new DeleteWidgetHandler(_uow, _user).Handle(new DeleteWidgetCommand(copy1.Id), default)).Success);
        Assert.False(await _db.DataDependencies.AsNoTracking().AnyAsync(d => d.SourceId == copy1.Id));
        Assert.Equal("NotFound", (await new GetWidgetHandler(_uow).Handle(new GetWidgetQuery(copy1.Id), default)).Errors.Single().ErrorCode.ToString());
    }

    [PostgresFact]
    public async Task Apps_and_three_level_menu_flow()
    {
        var published = new DynamicDashboard { Id = Guid.NewGuid(), Code = "tong-quan", Name = "Tổng quan", Status = "published" };
        var draft = new DynamicDashboard { Id = Guid.NewGuid(), Code = "nhap", Name = "Nháp", Status = "draft" };
        await _uow.Repository<DynamicDashboard>().AddRangeAsync([published, draft]);
        await _uow.SaveChangesAsync();

        var sal1 = Ok(await new CreateAppHandler(_uow).Handle(new CreateAppCommand
        {
            Code = "sal-01", Name = "SAL-01", DepartmentCodes = ["sales_cs", "MARKETING"], Status = "published",
            Appearance = JsonSerializer.SerializeToElement(new { navLayout = "side", theme = "blue" }),
        }, default));
        Assert.Equal(["SALES_CS", "MARKETING"], sal1.DepartmentCodes);
        Assert.Equal(4, await _db.AppRoles.CountAsync(r => r.AppId == sal1.Id && r.IsSystem));
        var sal2 = Ok(await new CreateAppHandler(_uow).Handle(new CreateAppCommand
        {
            Code = "sal-02", Name = "SAL-02", DepartmentCodes = ["SALES_CS"], Status = "published",
        }, default));
        Ok(await new CreateAppHandler(_uow).Handle(new CreateAppCommand { Code = "draft-app", Name = "Nháp", DepartmentCodes = ["SALES_CS"] }, default));
        Assert.Contains("không hợp lệ", Fail(await new CreateAppHandler(_uow).Handle(new CreateAppCommand
        {
            Code = "x", Name = "X", DepartmentCodes = ["KHONG_CO"],
        }, default)));
        Assert.Contains("navLayout", Fail(await new CreateAppHandler(_uow).Handle(new CreateAppCommand
        {
            Code = "y", Name = "Y", Appearance = JsonSerializer.SerializeToElement(new { navLayout = "left" }),
        }, default)));

        var tree = new List<MenuNodeDto>
        {
            new()
            {
                NodeType = "group", Title = "Báo cáo", Children =
                [
                    new()
                    {
                        NodeType = "group", Title = "Doanh số", Children =
                        [
                            new() { NodeType = "dashboard", Title = "Tổng quan", DashboardId = published.Id },
                            new() { NodeType = "dashboard", Title = "Đang làm", DashboardId = draft.Id },
                        ],
                    },
                    new() { NodeType = "group", Title = "Nhóm rỗng khi xem", Children = [new() { NodeType = "dashboard", Title = "Nháp", DashboardId = draft.Id }] },
                ],
            },
            new() { NodeType = "link", Title = "Lark", Url = "https://cnmedgroup.sg.larksuite.com" },
            new() { NodeType = "link", Title = "Ẩn", Url = "/data-studio", IsVisible = false },
        };
        var saved = Ok(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand { AppId = sal1.Id, Nodes = tree }, default));
        Assert.Equal("tong-quan", saved[0].Children[0].Children[0].TargetCode);
        Assert.Equal(3, (await _db.MenuNodes.AsNoTracking().SingleAsync(n => n.Id == saved[0].Children[0].Children[0].Id)).Level);
        Assert.Equal(5, Ok(await new GetAppHandler(_uow).Handle(new GetAppQuery(sal1.Id), default)).PageCount);

        Ok(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal2.Id, Nodes = [new() { NodeType = "dashboard", Title = "Tổng quan SAL-02", DashboardId = published.Id }],
        }, default));
        Assert.Single(Ok(await new GetAppMenuHandler(_uow).Handle(new GetAppMenuQuery(sal2.Id), default)));
        Assert.Equal(3, Ok(await new GetAppMenuHandler(_uow).Handle(new GetAppMenuQuery(sal1.Id), default)).Count);

        var resaved = Ok(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand { AppId = sal1.Id, Nodes = saved }, default));
        Assert.Equal(saved[0].Children[0].Children[0].Id, resaved[0].Children[0].Children[0].Id);
        Assert.Equal(8, await _db.MenuNodes.CountAsync(n => n.AppId == sal1.Id));

        MenuNodeDto Group(string title, params MenuNodeDto[] children) => new() { NodeType = "group", Title = title, Children = [.. children] };
        var page = new MenuNodeDto { NodeType = "dashboard", Title = "P", DashboardId = published.Id };
        Assert.Contains("không được ở cấp 3", Fail(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal1.Id, Nodes = [Group("1", Group("2", Group("3")))],
        }, default)));
        Assert.Contains("tối đa 3 cấp", Fail(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal1.Id, Nodes = [Group("1", Group("2", Group("3", page)))],
        }, default)));
        Assert.Contains("https://", Fail(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal1.Id, Nodes = [new() { NodeType = "link", Title = "Xấu", Url = "javascript:alert(1)" }],
        }, default)));
        Assert.Contains("không tồn tại", Fail(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal1.Id, Nodes = [page with { DashboardId = Guid.NewGuid() }],
        }, default)));
        Assert.Contains("Chỉ nhóm", Fail(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
        {
            AppId = sal1.Id, Nodes = [page with { Children = [page] }],
        }, default)));
        Assert.Equal(8, await _db.MenuNodes.CountAsync(n => n.AppId == sal1.Id));

        _user.Roles = ["tenant_user"];
        _userProxy.Current = new User { Id = ViewerId, Email = "a@x", FullName = "A", DepartmentCode = "SALES_CS" };
        var mine = Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default));
        Assert.Equal("SALES_CS", mine.Single().DepartmentCode);
        Assert.Equal(["sal-01", "sal-02"], mine.Single().Apps.Select(a => a.Code));

        var viewerMenu = Ok(await new GetMyAppMenuHandler(_uow, _userService, _user).Handle(new GetMyAppMenuQuery("sal-01"), default));
        Assert.Equal(["Báo cáo", "Lark"], viewerMenu.Select(n => n.Title));
        Assert.Equal(["Doanh số"], viewerMenu[0].Children.Select(n => n.Title));
        Assert.Equal(["Tổng quan"], viewerMenu[0].Children[0].Children.Select(n => n.Title));

        _userProxy.Current = new User { Id = ViewerId, Email = "a@x", FullName = "A", DepartmentCode = "MARKETING" };
        Assert.Equal(["sal-01"], Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default)).Single().Apps.Select(a => a.Code));
        Assert.False((await new GetMyAppMenuHandler(_uow, _userService, _user).Handle(new GetMyAppMenuQuery("sal-02"), default)).Success);

        _userProxy.Current = new User { Id = ViewerId, Email = "a@x", FullName = "A", DepartmentCode = "HR_ADMIN" };
        Assert.Empty(Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default)));
        await _uow.Repository<UserDepartmentMembership>().AddAsync(new UserDepartmentMembership { Id = Guid.NewGuid(), UserId = ViewerId, DepartmentCode = "SALES_CS" });
        await _uow.SaveChangesAsync();
        Assert.Equal(2, Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default)).Single().Apps.Count);

        Ok(await new UpdateAppHandler(_uow).Handle(new UpdateAppCommand
        {
            Id = sal2.Id, Code = "sal-02", Name = "SAL-02", DepartmentCodes = ["SALES_CS"], Status = "published", AccessMode = "roles_only",
        }, default));
        Assert.Equal(["sal-01"], Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default)).Single().Apps.Select(a => a.Code));
        var viewerRole = await _db.AppRoles.AsNoTracking().SingleAsync(r => r.AppId == sal2.Id && r.Code == "viewer");
        await _uow.Repository<AppRoleMember>().AddAsync(new AppRoleMember { Id = Guid.NewGuid(), RoleId = viewerRole.Id, SubjectType = "department", SubjectValue = "HR_ADMIN" });
        await _uow.SaveChangesAsync();
        var withRole = Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default));
        Assert.Contains(withRole.SelectMany(g => g.Apps), a => a.Code == "sal-02");

        _user.Roles = ["tenant_admin"];
        Assert.Equal(2, Ok(await new GetMyAppsHandler(_uow, _userService, _user).Handle(new GetMyAppsQuery(), default))
            .SelectMany(g => g.Apps).Select(a => a.Code).Distinct().Count());
        Assert.True((await new DeleteAppHandler(_uow, _user).Handle(new DeleteAppCommand(sal1.Id), default)).Success);
        Assert.Equal(0, await _db.MenuNodes.CountAsync(n => n.AppId == sal1.Id));
    }

    private async Task<Guid> SecondModelAsync()
    {
        var datasetId = Guid.NewGuid();
        await _uow.Repository<DataDataset>().AddAsync(new DataDataset { Id = datasetId, ConnectionId = Guid.Empty, Code = "kho", Name = "Kho", Kind = "lark_table" });
        await _uow.SaveChangesAsync();
        await using (var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString))
        {
            await connection.OpenAsync();
            foreach (var (sku, channel, qty) in new[] { ("S1", "TikTok", 5), ("S2", "Shopee", 7), ("S3", "TikTok", 1) })
            {
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                    VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                    """, connection);
                cmd.Parameters.AddWithValue("d", datasetId);
                cmd.Parameters.AddWithValue("c", Guid.Empty);
                cmd.Parameters.AddWithValue("e", sku);
                cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(new { sku, kenh_ban = channel, ton = qty }));
                cmd.Parameters.AddWithValue("t", _tenant);
                await cmd.ExecuteNonQueryAsync();
            }
        }
        Ok(await new SaveDatasetFieldsHandler(_uow).Handle(new SaveDatasetFieldsCommand
        {
            DatasetId = datasetId,
            Fields =
            [
                new() { Key = "sku", JsonPath = "$.sku", Label = "SKU", DataType = "text" },
                new() { Key = "kenh_ban", JsonPath = "$.kenh_ban", Label = "Kênh bán", DataType = "text" },
                new() { Key = "ton", JsonPath = "$.ton", Label = "Tồn", DataType = "integer" },
            ],
        }, default));
        var model = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand
        {
            Code = "kho_m",
            Name = "Kho",
            Definition = new DataModelDefinition
            {
                Sources = [new() { Alias = "k", DatasetId = datasetId }],
                Output = [new() { Key = "k.sku", Role = "id" }, new() { Key = "k.kenh_ban", Role = "dimension" }, new() { Key = "k.ton", Role = "measure" }],
            },
        }, default));
        Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default));
        return model.Id;
    }

    private static DashboardDraftItem WidgetItem(Guid widgetId, int y, int w = 8, int h = 6) => new()
    {
        Id = Guid.NewGuid(), Type = "widget", WidgetId = widgetId, Layout = new ItemLayout { Lg = new GridRect { X = 0, Y = y, W = w, H = h } },
    };

    [PostgresFact]
    public async Task Dashboard_editor_flow()
    {
        var ordersModel = await PublishedModelAsync();
        var stockModel = await SecondModelAsync();
        var revenue = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "doanh_thu", Name = "Doanh thu", WidgetType = "kpi", ModelId = ordersModel,
            Query = new() { Measures = [new() { Field = "o.tien" }] },
        }, default));
        var stock = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "ton_kho", Name = "Tồn kho", WidgetType = "kpi", ModelId = stockModel,
            Query = new() { Measures = [new() { Field = "k.ton" }] },
        }, default));

        var adminA = _user;
        var adminB = new FakeUser();
        _userProxy.Current = new User { Id = Guid.NewGuid(), Email = "a@x", FullName = "Nguyễn A" };

        var dashboard = Ok(await new CreateDashboardHandler(_uow, adminA).Handle(new CreateDashboardCommand { Code = "tong-quan", Name = "Tổng quan" }, default));
        Assert.Contains("đã được dùng", Fail(await new CreateDashboardHandler(_uow, adminA).Handle(new CreateDashboardCommand { Code = "tong-quan", Name = "Trùng" }, default)));
        var banner = new DashboardDraftItem
        {
            Id = Guid.NewGuid(), Type = "element", ElementType = "banner", Config = JsonSerializer.SerializeToElement(new { title = "Kinh doanh" }),
            Layout = new ItemLayout { Lg = new GridRect { W = 24, H = 4 } },
        };
        var kpiRevenue = WidgetItem(revenue.Id, 4, 4, 3);
        var kpiStock = WidgetItem(stock.Id, 4, 4, 3) with { Layout = new ItemLayout { Lg = new GridRect { X = 4, Y = 4, W = 4, H = 3 } } };
        var draft = new DashboardDraft
        {
            Items = [banner, kpiRevenue, kpiStock],
            Filters =
            [
                new()
                {
                    Key = "kenh", Label = "Kênh", Type = "multi_select",
                    OptionsSource = new FilterOptionsSource { ModelId = ordersModel, Field = "o.kenh" },
                    Mappings = [new() { ItemId = kpiRevenue.Id, Field = "o.kenh" }, new() { ItemId = kpiStock.Id, Field = "k.kenh_ban" }, new() { ItemId = banner.Id, Ignore = true }],
                },
            ],
        };
        Assert.Contains("không phải widget", Fail(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand { Id = dashboard.Id, Draft = draft }, default)));
        draft = draft with { Filters = [draft.Filters[0] with { Mappings = draft.Filters[0].Mappings.Take(2).ToList() }] };
        Assert.Contains("4 × 3", Fail(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand
        {
            Id = dashboard.Id, Draft = draft with { Items = [banner, kpiRevenue with { Layout = new() { Lg = new() { W = 2, H = 2 } } }, kpiStock] },
        }, default)));

        var saved = Ok(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand { Id = dashboard.Id, Draft = draft }, default));
        Assert.True(saved.Lock!.IsMine);
        Assert.Equal("Nguyễn A", saved.Lock.UserName);
        Assert.Equal(3, await _db.DashboardItems.CountAsync(i => i.DashboardId == dashboard.Id));
        Assert.Equal("multi_select", (await _db.DashboardFilters.SingleAsync(f => f.DashboardId == dashboard.Id)).FilterType);
        Assert.Equal(2, Ok(await new GetWidgetHandler(_uow).Handle(new GetWidgetQuery(revenue.Id), default)).UsageCount + Ok(await new GetWidgetHandler(_uow).Handle(new GetWidgetQuery(stock.Id), default)).UsageCount);

        var locked = await new SaveDashboardDraftHandler(_uow, adminB, _userService).Handle(new SaveDashboardDraftCommand { Id = dashboard.Id, Draft = draft }, default);
        Assert.Equal(ErrorCode.DashboardLocked, locked.Errors.Single().ErrorCode);
        Assert.Contains("Nguyễn A đang chỉnh", locked.Errors.Single().Description);
        Assert.False((await new LockDashboardHandler(_uow, adminB, _userService).Handle(new LockDashboardCommand { Id = dashboard.Id }, default)).Success);
        _userProxy.Current = new User { Id = Guid.NewGuid(), Email = "b@x", FullName = "Trần B" };
        var takeover = Ok(await new LockDashboardHandler(_uow, adminB, _userService).Handle(new LockDashboardCommand { Id = dashboard.Id, Takeover = true }, default));
        Assert.Equal("Trần B", takeover.UserName);
        Assert.Contains("Trần B", Fail(await new PublishDashboardHandler(_uow, adminA).Handle(new PublishDashboardCommand { Id = dashboard.Id }, default)));
        Assert.True((await new UnlockDashboardHandler(_uow, adminB).Handle(new UnlockDashboardCommand(dashboard.Id), default)).Success);

        await new LockDashboardHandler(_uow, adminB, _userService).Handle(new LockDashboardCommand { Id = dashboard.Id }, default);
        await _db.Database.ExecuteSqlRawAsync("UPDATE db_dashboards SET locked_at = now() - interval '6 minutes' WHERE id = {0}", dashboard.Id);
        _db.ChangeTracker.Clear();
        Ok(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand { Id = dashboard.Id, Draft = draft }, default));

        Dictionary<string, JsonElement> Kenh(params string[] v) => new() { ["kenh"] = JsonSerializer.SerializeToElement(v) };
        decimal Value(TabularResult r) => Convert.ToDecimal(r.Rows.Single()[0]);
        var preview = new PreviewDashboardItemDataHandler(_uow, _queryService);
        Assert.Equal(400m, Value(Ok(await preview.Handle(new PreviewDashboardItemDataCommand { Id = dashboard.Id, ItemId = kpiRevenue.Id }, default))));
        Assert.Equal(150m, Value(Ok(await preview.Handle(new PreviewDashboardItemDataCommand { Id = dashboard.Id, ItemId = kpiRevenue.Id, Filters = Kenh("TikTok") }, default))));
        Assert.Equal(6m, Value(Ok(await preview.Handle(new PreviewDashboardItemDataCommand { Id = dashboard.Id, ItemId = kpiStock.Id, Filters = Kenh("TikTok") }, default))));
        Assert.Equal(13m, Value(Ok(await preview.Handle(new PreviewDashboardItemDataCommand { Id = dashboard.Id, ItemId = kpiStock.Id, Filters = Kenh("TikTok", "Shopee") }, default))));
        Assert.Contains("không phải widget", Fail(await preview.Handle(new PreviewDashboardItemDataCommand { Id = dashboard.Id, ItemId = banner.Id }, default)));

        var options = Ok(await new GetDashboardFilterOptionsHandler(_uow, new SingleMediator(_queryService)).Handle(new GetDashboardFilterOptionsQuery { Id = dashboard.Id, Key = "kenh" }, default));
        Assert.Equal(["TikTok", "Shopee"], options.Select(o => o.Label));
        Assert.Equal(2, options[0].Count);

        var v1 = Ok(await new PublishDashboardHandler(_uow, adminA).Handle(new PublishDashboardCommand { Id = dashboard.Id, ChangeNote = "Bản đầu" }, default));
        Assert.Equal(("published", 1, false), (v1.Status, v1.PublishedVersion!.Value, v1.HasUnpublishedChanges));
        var modelDep = await _db.DataDependencies.AsNoTracking().SingleAsync(d => d.SourceId == dashboard.Id && d.TargetType == "model" && d.TargetId == stockModel);
        Assert.Equal(["k.kenh_ban", "k.ton"], modelDep.Fields);

        Ok(await new UpdateWidgetHandler(_uow, _queryService).Handle(new UpdateWidgetCommand
        {
            Id = revenue.Id, Code = "doanh_thu", Name = "Doanh thu (đếm)", WidgetType = "kpi", ModelId = ordersModel,
            Query = new() { Measures = [new() { Field = "o.ma", Agg = "count" }] },
        }, default));
        var snapshot = Ok(await new GetDashboardVersionHandler(_uow).Handle(new GetDashboardVersionQuery(dashboard.Id, 1), default));
        Assert.Equal("o.tien", snapshot.Widgets[revenue.Id].Query!.Measures.Single().Field);
        Assert.Equal(1, snapshot.Widgets[revenue.Id].Version);
        Assert.Equal(2, Ok(await new GetDashboardHandler(_uow, adminA).Handle(new GetDashboardQuery(dashboard.Id), default)).Widgets.Single(w => w.Id == revenue.Id).Version);

        var stockEntity = await _db.DataModels.AsNoTracking().SingleAsync(m => m.Id == stockModel);
        var stockDef = DataModelDefinition.Parse(stockEntity.DraftDefinitionJson);
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand
        {
            Id = stockModel, Definition = stockDef with { Output = stockDef.Output.Where(o => o.Key != "k.kenh_ban").ToList() },
        }, default));
        Assert.False(Ok(await new GetDataModelImpactHandler(_uow, _tenantContext).Handle(new GetDataModelImpactQuery(stockModel), default)).CanPublish);
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand { Id = stockModel, Definition = stockDef }, default));

        Ok(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand
        {
            Id = dashboard.Id, Draft = draft with { Items = [banner, kpiRevenue], Filters = [draft.Filters[0] with { Mappings = [draft.Filters[0].Mappings[0]] }] },
        }, default));
        Assert.True(Ok(await new GetDashboardHandler(_uow, adminA).Handle(new GetDashboardQuery(dashboard.Id), default)).HasUnpublishedChanges);
        Ok(await new PublishDashboardHandler(_uow, adminA).Handle(new PublishDashboardCommand { Id = dashboard.Id }, default));
        var versions = Ok(await new GetDashboardVersionsHandler(_uow).Handle(new GetDashboardVersionsQuery(dashboard.Id), default));
        Assert.Equal([(2, 2, true), (1, 3, false)], versions.Select(v => (v.Version, v.ItemCount, v.IsCurrent)));
        Assert.False(await _db.DataDependencies.AnyAsync(d => d.SourceId == dashboard.Id && d.TargetId == stockModel));
        var restored = Ok(await new RestoreDashboardVersionHandler(_uow, adminA, _userService).Handle(new RestoreDashboardVersionCommand(dashboard.Id, 1), default));
        Assert.Equal(3, restored.Draft.Items.Count);
        Assert.Equal(2, restored.PublishedVersion);
        Assert.True(restored.HasUnpublishedChanges);

        var status = new ChangeDashboardStatusHandler(_uow, adminA);
        Assert.Equal("hidden", Ok(await status.Handle(new ChangeDashboardStatusCommand { Id = dashboard.Id, Status = "hidden" }, default)).Status);
        Assert.Contains("Không chuyển được", Fail(await status.Handle(new ChangeDashboardStatusCommand { Id = dashboard.Id, Status = "draft" }, default)));
        Ok(await status.Handle(new ChangeDashboardStatusCommand { Id = dashboard.Id, Status = "published" }, default));
        Ok(await status.Handle(new ChangeDashboardStatusCommand { Id = dashboard.Id, Status = "archived" }, default));
        Assert.Contains("lưu trữ", Fail(await new SaveDashboardDraftHandler(_uow, adminA, _userService).Handle(new SaveDashboardDraftCommand { Id = dashboard.Id, Draft = draft }, default)));
        Assert.Contains("lưu trữ", Fail(await new PublishDashboardHandler(_uow, adminA).Handle(new PublishDashboardCommand { Id = dashboard.Id }, default)));

        Assert.Contains("dashboard", Fail(await new DeleteWidgetHandler(_uow, adminA).Handle(new DeleteWidgetCommand(stock.Id), default)));
        var copy = Ok(await new DuplicateDashboardHandler(_uow, adminA).Handle(new DuplicateDashboardCommand(dashboard.Id), default));
        Assert.Equal("tong-quan-copy", copy.Code);
        Assert.Empty(copy.Draft.Items.Select(i => i.Id).Intersect(restored.Draft.Items.Select(i => i.Id)));
        Assert.Equal(copy.Draft.Items.Single(i => i.WidgetId == revenue.Id).Id, copy.Draft.Filters[0].Mappings[0].ItemId);

        var app = Ok(await new CreateAppHandler(_uow).Handle(new CreateAppCommand { Code = "app-x", Name = "X" }, default));
        Ok(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand { AppId = app.Id, Nodes = [new() { NodeType = "dashboard", Title = "TQ", DashboardId = dashboard.Id }] }, default));
        Ok(await status.Handle(new ChangeDashboardStatusCommand { Id = dashboard.Id, Status = "draft" }, default));
        Assert.Contains("menu", Fail(await new DeleteDashboardHandler(_uow, adminA).Handle(new DeleteDashboardCommand(dashboard.Id), default)));
        Assert.Equal(["X"], Ok(await new GetDashboardHandler(_uow, adminA).Handle(new GetDashboardQuery(dashboard.Id), default)).UsedInApps);
        Assert.True((await new DeleteDashboardHandler(_uow, adminA).Handle(new DeleteDashboardCommand(copy.Id), default)).Success);
        Assert.Equal(0, await _db.DashboardItems.CountAsync(i => i.DashboardId == copy.Id));
    }

    [PostgresFact]
    public async Task Viewer_permissions_and_row_security()
    {
        var subA = Guid.NewGuid();
        var subB = Guid.NewGuid();
        var datasetId = Guid.NewGuid();
        await _uow.Repository<DataDataset>().AddAsync(new DataDataset { Id = datasetId, ConnectionId = Guid.Empty, Code = "ban_hang", Name = "Bán hàng", Kind = "lark_table" });
        await _uow.SaveChangesAsync();
        await using (var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString))
        {
            await connection.OpenAsync();
            foreach (var (ma, kenh, tien, sub, phong, sdt) in new[]
                     {
                         ("B1", "TikTok", 100, subA, "MARKETING", "0901"),
                         ("B2", "Shopee", 200, subA, "FINANCE_ACCOUNTING", "0902"),
                         ("B3", "Shopee", 300, subB, "MARKETING", "0903"),
                     })
            {
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                    VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                    """, connection);
                cmd.Parameters.AddWithValue("d", datasetId);
                cmd.Parameters.AddWithValue("c", Guid.Empty);
                cmd.Parameters.AddWithValue("e", ma);
                cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(new { ma, kenh, tien, sub = sub.ToString(), phong, sdt }));
                cmd.Parameters.AddWithValue("t", _tenant);
                await cmd.ExecuteNonQueryAsync();
            }
        }
        Ok(await new SaveDatasetFieldsHandler(_uow).Handle(new SaveDatasetFieldsCommand
        {
            DatasetId = datasetId,
            Fields =
            [
                new() { Key = "ma", JsonPath = "$.ma", Label = "Mã", DataType = "text" },
                new() { Key = "kenh", JsonPath = "$.kenh", Label = "Kênh", DataType = "text" },
                new() { Key = "tien", JsonPath = "$.tien", Label = "Tiền", DataType = "money" },
                new() { Key = "sub", JsonPath = "$.sub", Label = "Công ty con", DataType = "text" },
                new() { Key = "phong", JsonPath = "$.phong", Label = "Phòng ban", DataType = "text" },
                new() { Key = "sdt", JsonPath = "$.sdt", Label = "SĐT", DataType = "text", IsPii = true },
            ],
        }, default));
        var model = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand
        {
            Code = "ban_hang_m",
            Name = "Bán hàng",
            Definition = new DataModelDefinition
            {
                Sources = [new() { Alias = "b", DatasetId = datasetId }],
                Output =
                [
                    new() { Key = "b.ma", Role = "id" }, new() { Key = "b.kenh", Role = "dimension" }, new() { Key = "b.sdt", Role = "dimension" },
                    new() { Key = "b.tien", Role = "measure" }, new() { Key = "b.sub", Role = "dimension" }, new() { Key = "b.phong", Role = "dimension" },
                ],
                RowSecurity = new ModelRowSecurity { SubTenantField = "b.sub", DepartmentField = "b.phong" },
            },
        }, default));
        Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default));

        var kpi = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "tong_tien", Name = "Tổng tiền", WidgetType = "kpi", ModelId = model.Id, Query = new() { Measures = [new() { Field = "b.tien" }] },
        }, default));
        var table = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle(new CreateWidgetCommand
        {
            Code = "ds_khach", Name = "Khách", WidgetType = "table", ModelId = model.Id,
            Query = new() { Mode = "rows", Dimensions = [new() { Field = "b.sdt" }, new() { Field = "b.kenh" }] },
            Interactions = JsonSerializer.SerializeToElement(new { export = new[] { "xlsx" } }),
        }, default));

        _user.Roles = ["TenantAdmin"];
        _userProxy.Current = new User { Id = Guid.NewGuid(), Email = "admin@x", FullName = "Admin" };
        async Task PublishDashboardAsync(string code, DashboardDraft draft)
        {
            var d = Ok(await new CreateDashboardHandler(_uow, _user).Handle(new CreateDashboardCommand { Code = code, Name = code }, default));
            Ok(await new SaveDashboardDraftHandler(_uow, _user, _userService).Handle(new SaveDashboardDraftCommand { Id = d.Id, Draft = draft }, default));
            Ok(await new PublishDashboardHandler(_uow, _user).Handle(new PublishDashboardCommand { Id = d.Id }, default));
        }
        async Task<Guid> AppAsync(string code, string department, string dashboardCode)
        {
            var app = Ok(await new CreateAppHandler(_uow).Handle(new CreateAppCommand { Code = code, Name = code, DepartmentCodes = [department], Status = "published" }, default));
            var dashboardId = await _db.DynamicDashboards.Where(x => x.TenantId == _tenant && x.Code == dashboardCode).Select(x => x.Id).SingleAsync();
            Ok(await new SaveAppMenuHandler(_uow).Handle(new SaveAppMenuCommand
            {
                AppId = app.Id,
                Nodes = [new() { NodeType = "group", Title = "Báo cáo", Children = [new() { NodeType = "dashboard", Title = "Trang " + dashboardCode, DashboardId = dashboardId }] }],
            }, default));
            return app.Id;
        }

        var finKpi = WidgetItem(kpi.Id, 0, 4, 3);
        await PublishDashboardAsync("tai-chinh", new DashboardDraft { Items = [finKpi] });
        await AppAsync("fin-app", "FINANCE_ACCOUNTING", "tai-chinh");

        var mktKpi = WidgetItem(kpi.Id, 0, 4, 3);
        var mktTable = WidgetItem(table.Id, 3);
        var financeOnly = WidgetItem(kpi.Id, 9, 4, 3) with { Visibility = new ItemVisibility { Departments = ["FINANCE_ACCOUNTING"] } };
        var adminOnly = new DashboardDraftItem
        {
            Id = Guid.NewGuid(), Type = "element", ElementType = "label", Config = JsonSerializer.SerializeToElement(new { text = "Chỉ admin" }),
            Layout = new ItemLayout { Lg = new GridRect { X = 0, Y = 12, W = 6, H = 2 } }, Visibility = new ItemVisibility { Roles = ["tenant_admin"] },
        };
        await PublishDashboardAsync("marketing", new DashboardDraft
        {
            Items = [mktKpi, mktTable, financeOnly, adminOnly],
            Filters =
            [
                new()
                {
                    Key = "kenh", Label = "Kênh", Type = "multi_select", OptionsSource = new FilterOptionsSource { ModelId = model.Id, Field = "b.kenh" },
                    Mappings = [new() { ItemId = mktKpi.Id, Field = "b.kenh" }, new() { ItemId = mktTable.Id, Field = "b.kenh" }],
                },
            ],
        });
        var mktApp = await AppAsync("mkt-app", "MARKETING", "marketing");

        var getDashboard = new GetViewerDashboardHandler(_uow, _userService, _user);
        var itemData = new ViewerItemDataHandler(_uow, _userService, _user, _queryService);
        var export = new ExportViewerItemHandler(_uow, _userService, _user, _queryService);
        Task<BaseResult<TabularResult>> Data(string slug, Guid itemId) => itemData.Handle(new ViewerItemDataCommand { Slug = slug, ItemId = itemId }, default);
        Task<BaseResult<ViewerDashboardDto>> View(string slug, string? app = null) => getDashboard.Handle(new GetViewerDashboardQuery(slug, app), default);
        static ErrorCode Code<T>(BaseResult<T> r) => r.Errors.Single().ErrorCode;
        decimal Value(TabularResult r) => Convert.ToDecimal(r.Rows.Single()[0]);

        Assert.Equal(600m, Value(Ok(await Data("marketing", mktKpi.Id))));
        Assert.Contains("0901", Ok(await Data("marketing", mktTable.Id)).Rows.Select(r => r[0]?.ToString()));
        Assert.Equal(4, Ok(await View("marketing")).Draft.Items.Count);

        _user.Roles = ["TenantUser"];
        var viewer = new User { Id = ViewerId, Email = "mkt@x", FullName = "Mkt", DepartmentCode = "MARKETING", SubTenantId = subA };
        _userProxy.Current = viewer;

        Assert.Equal(ErrorCode.NoPermission, Code(await View("tai-chinh")));
        Assert.Equal(ErrorCode.NoPermission, Code(await Data("tai-chinh", finKpi.Id)));
        Assert.Equal(ErrorCode.NoPermission, Code(await Data("marketing", finKpi.Id)));
        Assert.Equal(ErrorCode.NotFound, Code(await View("khong-co")));

        var view = Ok(await View("marketing", "mkt-app"));
        Assert.Equal([mktKpi.Id, mktTable.Id], view.Draft.Items.Select(i => i.Id));
        Assert.Equal(["mkt-app", "Báo cáo", "Trang marketing"], view.Breadcrumb);
        Assert.Equal(("mkt-app", true), (view.App!.Code, view.CanExport));
        Assert.Equal(2, view.Widgets.Count);
        Assert.Equal(ErrorCode.NoPermission, Code(await Data("marketing", financeOnly.Id)));
        Assert.Equal(ErrorCode.NoPermission, Code(await View("marketing", "fin-app")));

        Assert.Equal(100m, Value(Ok(await Data("marketing", mktKpi.Id))));
        var rows = Ok(await Data("marketing", mktTable.Id)).Rows;
        Assert.Equal([("••••", "TikTok")], rows.Select(r => (r[0]?.ToString(), r[1]?.ToString())));
        var options = Ok(await new ViewerFilterOptionsHandler(_uow, _userService, _user, new SingleMediator(_queryService))
            .Handle(new ViewerFilterOptionsQuery { Slug = "marketing", Key = "kenh" }, default));
        Assert.Equal(["TikTok"], options.Select(o => o.Label));

        viewer.SubTenantId = subB;
        Assert.Equal(300m, Value(Ok(await Data("marketing", mktKpi.Id))));
        viewer.SubTenantId = subA;

        var file = Ok(await export.Handle(new ExportViewerItemCommand { Slug = "marketing", ItemId = mktTable.Id, Format = "xlsx" }, default));
        Assert.EndsWith(".xlsx", file.FileName);
        Assert.Equal(ErrorCode.NoPermission, Code(await export.Handle(new ExportViewerItemCommand { Slug = "marketing", ItemId = mktTable.Id, Format = "csv" }, default)));

        _user.Roles = ["TenantAdmin"];
        var perms = Ok(await new GetAppPermissionsHandler(_uow).Handle(new GetAppPermissionsQuery(mktApp), default));
        Assert.Contains(perms.Warnings, w => w.Contains("chưa gán cho phòng ban"));
        var pageId = perms.Pages.Single(p => p.MenuNodeId is not null).MenuNodeId;
        SaveAppPermissionsCommand Perms(bool canView, bool canExport) => new()
        {
            AppId = mktApp,
            Roles = perms.Roles.Select(r => r.Code == "viewer" ? r with { Members = [new() { SubjectType = "department", SubjectValue = "marketing" }] } : r).ToList(),
            Pages = [new() { MenuNodeId = pageId, Perms = [new() { RoleCode = "viewer", CanView = canView, CanExport = canExport }] }],
        };
        var saved = Ok(await new SaveAppPermissionsHandler(_uow, _user).Handle(Perms(true, false), default));
        Assert.Equal("MARKETING", saved.Roles.Single(r => r.Code == "viewer").Members.Single().SubjectValue);
        Assert.Contains("vai trò hệ thống", Fail(await new SaveAppPermissionsHandler(_uow, _user).Handle(Perms(true, true) with { Roles = [] }, default)));

        _user.Roles = ["TenantUser"];
        Assert.False(Ok(await View("marketing")).CanExport);
        Assert.Contains("quyền xuất", Fail(await export.Handle(new ExportViewerItemCommand { Slug = "marketing", ItemId = mktTable.Id, Format = "xlsx" }, default)));
        _user.Roles = ["TenantAdmin"];
        Ok(await new SaveAppPermissionsHandler(_uow, _user).Handle(Perms(false, false), default));
        _user.Roles = ["TenantUser"];
        Assert.Equal(ErrorCode.NoPermission, Code(await Data("marketing", mktKpi.Id)));

        _user.Roles = ["TenantAdmin"];
        Ok(await new SaveAppPermissionsHandler(_uow, _user).Handle(Perms(true, true), default));
        var mktId = await _db.DynamicDashboards.Where(x => x.TenantId == _tenant && x.Code == "marketing").Select(x => x.Id).SingleAsync();
        Ok(await new ChangeDashboardStatusHandler(_uow, _user).Handle(new ChangeDashboardStatusCommand { Id = mktId, Status = "hidden" }, default));
        Ok(await View("marketing"));
        _user.Roles = ["TenantUser"];
        Assert.Equal(ErrorCode.DashboardHidden, Code(await View("marketing")));
        Assert.Equal(ErrorCode.DashboardHidden, Code(await Data("marketing", mktKpi.Id)));
    }

    private sealed class FakeQueue : IQueuePublisher
    {
        public List<object> Messages { get; } = [];
        public Task PublishAsync<T>(string destination, T payload, string? correlationId = null, CancellationToken cancellationToken = default) where T : class
        {
            Messages.Add(payload);
            return Task.CompletedTask;
        }
    }

    [PostgresFact]
    public async Task Dynamic_form_publish_submit_and_update()
    {
        _user.Roles = ["TenantAdmin"];
        _userProxy.Current = new User { Id = Guid.NewGuid(), Email = "admin@x", FullName = "Admin" };
        var definition = new FormDefinition
        {
            Fields =
            [
                new() { Key = "loai", Type = "select", Label = "Loại", Required = true, Options = [new("ban", "Bán"), new("tra", "Trả")] },
                new() { Key = "so_luong", Type = "integer", Label = "Số lượng", Required = true, Min = 1 },
                new() { Key = "ghi_chu", Type = "text", Label = "Ghi chú" },
                new() { Key = "nguoi_nhap", Type = "user", Label = "Người nhập", Hidden = true, Default = JsonSerializer.SerializeToElement("{{user.id}}") },
            ],
        };
        var form = Ok(await new CreateFormHandler(_uow).Handle(new CreateFormCommand { Code = "phieu-tra", Name = "Phiếu trả hàng", Definition = definition }, default));
        Assert.Contains("Mã form gồm", Fail(await new CreateFormHandler(_uow).Handle(new CreateFormCommand { Code = "Sai Ma", Name = "x" }, default)));

        var getForm = new GetPublicFormHandler(_uow, _userService, _user);
        Assert.Equal(ErrorCode.NotFound, (await getForm.Handle(new GetPublicFormQuery("phieu-tra", null, null), default)).Errors.Single().ErrorCode);

        var published = Ok(await new PublishFormHandler(_uow, _user).Handle(new PublishFormCommand(form.Id), default));
        Assert.Equal(("published", 1), (published.Status, published.PublishedVersion!.Value));
        var dataset = await _db.Set<DataDataset>().AsNoTracking().SingleAsync(d => d.Id == published.DatasetId);
        Assert.Equal(("form", "form:phieu-tra"), (dataset.Kind, dataset.Code));
        Assert.Equal("internal_form", (await _db.Set<Connection>().AsNoTracking().SingleAsync(c => c.Id == dataset.ConnectionId)).ConnectorType);
        var fields = await _db.Set<DatasetField>().AsNoTracking().Where(f => f.DatasetId == dataset.Id).ToDictionaryAsync(f => f.Key);
        Assert.Equal(("integer", "$.so_luong"), (fields["so_luong"].DataType, fields["so_luong"].JsonPath));
        Assert.Equal("option", fields["loai"].DisplayType);
        Assert.Equal("$._meta.submitted_at", fields["meta_submitted_at"].JsonPath);

        _user.Roles = ["TenantUser"];
        var viewer = new User { Id = ViewerId, Email = "mkt@x", FullName = "Nhân viên Mkt", DepartmentCode = "MARKETING" };
        _userProxy.Current = viewer;
        var queue = new FakeQueue();
        var submit = new SubmitFormHandler(_uow, _userService, _user, _tenantContext, _queryService, queue, NullLogger<SubmitFormHandler>.Instance);
        Dictionary<string, JsonElement> Values(object v) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(v))!;

        var view = Ok(await getForm.Handle(new GetPublicFormQuery("phieu-tra", null, null), default));
        Assert.True(view.CanSubmit);
        Assert.Contains("Idempotency-Key", Fail(await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", Values = Values(new { loai = "ban", so_luong = 1 }) }, default)));

        var invalid = await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", IdempotencyKey = "key-invalid-1", Values = Values(new { loai = "doi", so_luong = "hai" }) }, default);
        Assert.Equal(["loai", "so_luong"], invalid.Errors.Select(e => e.FieldName).Order());

        var first = Ok(await submit.Handle(new SubmitFormCommand
        {
            Code = "phieu-tra", IdempotencyKey = "key-0001", SourceDashboard = "tong-quan",
            Values = Values(new { loai = "tra", so_luong = 2, ghi_chu = "lỗi", nguoi_nhap = Guid.NewGuid() }),
        }, default));
        Assert.True(first.Created);
        var again = Ok(await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", IdempotencyKey = "key-0001", Values = Values(new { loai = "tra", so_luong = 9 }) }, default));
        Assert.True(again.Duplicate);
        Assert.Equal(first.RecordId, again.RecordId);
        Assert.Equal(1, await _db.Set<RawIngestRecord>().CountAsync(r => r.DatasetId == dataset.Id));
        Assert.Single(queue.Messages);

        var record = await _db.Set<RawIngestRecord>().AsNoTracking().SingleAsync(r => r.DatasetId == dataset.Id);
        Assert.Equal(ViewerId.ToString(), ((JsonElement)record.Payload["nguoi_nhap"]!).GetString());
        var meta = (JsonElement)record.Payload["_meta"]!;
        Assert.Equal(("MARKETING", "tong-quan", 1), (meta.GetProperty("department_code").GetString(), meta.GetProperty("source_dashboard").GetString(), meta.GetProperty("revision").GetInt32()));

        _user.Roles = ["TenantAdmin"];
        var model = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand
        {
            Code = "phieu_tra_m", Name = "Phiếu trả",
            Definition = new DataModelDefinition
            {
                Sources = [new() { Alias = "p", DatasetId = dataset.Id }],
                Output = [new() { Key = "p.loai", Role = "dimension" }, new() { Key = "p.so_luong", Role = "measure" }, new() { Key = "p.meta_submitted_by_name", Role = "dimension" }],
            },
        }, default));
        Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default));
        var sum = Ok(await _queryService.ExecuteAsync(new ModelQueryRequest { ModelId = model.Id, IsAdmin = true, Spec = new() { Dimensions = [new() { Field = "p.meta_submitted_by_name" }], Measures = [new() { Field = "p.so_luong" }] } }));
        Assert.Equal(("Nhân viên Mkt", 2m), ((string)sum.Rows.Single()[0]!, Convert.ToDecimal(sum.Rows.Single()[1])));

        _user.Roles = ["TenantUser"];
        _userProxy.Current = new User { Id = Guid.NewGuid(), Email = "khac@x", FullName = "Người khác", DepartmentCode = "MARKETING" };
        Assert.Contains("do mình gửi", Fail(await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", Mode = "update", RecordId = first.RecordId, Values = Values(new { loai = "ban", so_luong = 5 }) }, default)));
        Assert.False(Ok(await getForm.Handle(new GetPublicFormQuery("phieu-tra", "update", first.RecordId), default)).CanSubmit);
        _userProxy.Current = viewer;
        var prefill = Ok(await getForm.Handle(new GetPublicFormQuery("phieu-tra", "update", first.RecordId), default));
        Assert.Equal(2, prefill.Values!["so_luong"].GetInt32());
        var updated = Ok(await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", Mode = "update", RecordId = first.RecordId, Values = Values(new { loai = "ban", so_luong = 5 }) }, default));
        Assert.Equal(2, updated.Revision);
        _db.ChangeTracker.Clear();
        record = await _db.Set<RawIngestRecord>().AsNoTracking().SingleAsync(r => r.DatasetId == dataset.Id);
        Assert.Equal(5, ((JsonElement)record.Payload["so_luong"]!).GetInt32());
        Assert.False(record.Payload.ContainsKey("ghi_chu"));
        var history = (JsonElement)record.Payload["_history"]!;
        Assert.Equal("lỗi", history[0].GetProperty("values").GetProperty("ghi_chu").GetString());
        Assert.Equal(ViewerId.ToString(), ((JsonElement)record.Payload["_meta"]!).GetProperty("submitted_by").GetString());

        _user.Roles = ["TenantAdmin"];
        var submissions = await new GetFormSubmissionsHandler(_uow).Handle(new GetFormSubmissionsQuery { Id = form.Id }, default);
        Assert.Equal(("Nhân viên Mkt", 2), (submissions.Data.Single().SubmittedByName, submissions.Data.Single().Revision));

        var v2 = definition with { Fields = [.. definition.Fields.Where(f => f.Key != "ghi_chu"), new() { Key = "ngay", Type = "date", Label = "Ngày trả" }] };
        Ok(await new UpdateFormDraftHandler(_uow).Handle(new UpdateFormDraftCommand { Id = form.Id, Name = "Phiếu trả hàng", Definition = v2, Settings = new() }, default));
        Assert.Equal(2, Ok(await new PublishFormHandler(_uow, _user).Handle(new PublishFormCommand(form.Id), default)).PublishedVersion);
        _db.ChangeTracker.Clear();
        fields = await _db.Set<DatasetField>().AsNoTracking().Where(f => f.DatasetId == dataset.Id).ToDictionaryAsync(f => f.Key);
        Assert.Equal(("deprecated", "active"), (fields["ghi_chu"].Status, fields["ngay"].Status));
        var badType = v2 with { Fields = v2.Fields.Select(f => f.Key == "so_luong" ? f with { Type = "text" } : f).ToList() };
        var detail = Ok(await new UpdateFormDraftHandler(_uow).Handle(new UpdateFormDraftCommand { Id = form.Id, Name = "Phiếu trả hàng", Definition = badType, Settings = new() }, default));
        Assert.Contains(detail.Issues, i => i.Contains("so_luong"));
        Assert.Contains("so_luong", Fail(await new PublishFormHandler(_uow, _user).Handle(new PublishFormCommand(form.Id), default)));

        Ok(await new UpdateFormDraftHandler(_uow).Handle(new UpdateFormDraftCommand { Id = form.Id, Name = "Phiếu trả hàng", Definition = v2, Settings = new() { SubmitDepartments = ["finance_accounting"] } }, default));
        _user.Roles = ["TenantUser"];
        Assert.Equal(ErrorCode.NoPermission, (await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", IdempotencyKey = "key-0002", Values = Values(new { loai = "ban", so_luong = 1 }) }, default)).Errors.Single().ErrorCode);
        _user.Roles = ["TenantAdmin"];
        Ok(await new ChangeFormStatusHandler(_uow).Handle(new ChangeFormStatusCommand { Id = form.Id, Status = "closed" }, default));
        Assert.Contains("đã đóng", Fail(await submit.Handle(new SubmitFormCommand { Code = "phieu-tra", IdempotencyKey = "key-0003", Values = Values(new { loai = "ban", so_luong = 1 }) }, default)));
    }

    [PostgresFact]
    public async Task Asset_upload_to_rustfs()
    {
        var files = new AppCore.Infrastructure.Resources.Services.MinIOService(
            Microsoft.Extensions.Options.Options.Create(new AppCore.Infrastructure.Resources.Settings.MinioSettings
            {
                Endpoint = Environment.GetEnvironmentVariable("DD_TEST_S3") ?? "localhost:9000",
                AccessKey = "appcore",
                SecretKey = "appcore-secret",
            }),
            NullLogger<AppCore.Infrastructure.Resources.Services.MinIOService>.Instance);

        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var uploaded = Ok(await new UploadAssetHandler(_uow, files, _tenantContext).Handle(new UploadAssetCommand { FileName = "../banner.png", Content = png }, default));
        Assert.Equal(("banner.png", "image/png", 1, 1), (uploaded.FileName, uploaded.ContentType, uploaded.Width!.Value, uploaded.Height!.Value));
        Assert.StartsWith($"/api/public/assets/{_tenant}/", uploaded.Url);

        var file = uploaded.Url.Split('/').Last();
        var read = Ok(await new GetPublicAssetHandler(files).Handle(new GetPublicAssetQuery(_tenant, file), default));
        using (var ms = new MemoryStream())
        {
            await read.Content.CopyToAsync(ms);
            Assert.Equal(png, ms.ToArray());
        }
        Assert.Equal("image/png", read.ContentType);
        Assert.False((await new GetPublicAssetHandler(files).Handle(new GetPublicAssetQuery(_tenant, "../../x.png"), default)).Success);

        Assert.Contains("không an toàn", Fail(await new UploadAssetHandler(_uow, files, _tenantContext).Handle(new UploadAssetCommand
        {
            FileName = "x.svg", Content = System.Text.Encoding.UTF8.GetBytes("<svg onload=\"alert(1)\"></svg>"),
        }, default)));
        Assert.Contains("Chỉ nhận ảnh", Fail(await new UploadAssetHandler(_uow, files, _tenantContext).Handle(new UploadAssetCommand
        {
            FileName = "x.png", Content = System.Text.Encoding.UTF8.GetBytes("<html>not an image</html>"),
        }, default)));

        Assert.Single((await new GetAssetsHandler(_uow).Handle(new GetAssetsQuery(), default)).Data!);
        Assert.True((await new DeleteAssetHandler(_uow, files, _user).Handle(new DeleteAssetCommand(uploaded.Id), default)).Success);
        Assert.False((await new GetPublicAssetHandler(files).Handle(new GetPublicAssetQuery(_tenant, file), default)).Success);
    }

    [PostgresFact]
    public async Task Ai_commentary_job_flow()
    {
        var modelId = await PublishedModelAsync();
        var today = AiCommentaryWorker.TodayVn();
        var yesterday = today.AddDays(-1);
        await using (var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString))
        {
            await connection.OpenAsync();
            foreach (var (code, channel, amount, day) in new[] { ("Y1", "TikTok", 300, yesterday), ("Y2", "Shopee", 120, yesterday), ("H1", "TikTok", 90, yesterday.AddDays(-3)) })
            {
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                    VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                    """, connection);
                cmd.Parameters.AddWithValue("d", _datasetId);
                cmd.Parameters.AddWithValue("c", Guid.Empty);
                cmd.Parameters.AddWithValue("e", code);
                cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(new { ma = code, kenh = channel, tien = amount, ngay = day.ToString("yyyy-MM-dd") }));
                cmd.Parameters.AddWithValue("t", _tenant);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        var bar = new QuerySpec
        {
            Dimensions = [new() { Field = "o.kenh" }],
            Measures = [new() { Field = "o.tien", Agg = "sum" }],
            Filters = [new() { Field = "o.ngay", Op = "relative", Value = JsonSerializer.SerializeToElement("last_30_days") }],
        };
        WidgetBody Body(object aiCommentary) => new CreateWidgetCommand
        {
            Code = "dt_kenh_ai",
            Name = "Doanh thu theo kênh",
            WidgetType = "bar",
            ModelId = modelId,
            Query = bar,
            Interactions = JsonSerializer.SerializeToElement(new { aiCommentary }),
        };

        Assert.Contains("Số kỳ lịch sử", Fail(await new CreateWidgetHandler(_uow, _queryService).Handle(
            (CreateWidgetCommand)Body(new { enabled = true, frequency = "daily", historyPeriods = 3 }), default)));
        var widget = Ok(await new CreateWidgetHandler(_uow, _queryService).Handle((CreateWidgetCommand)Body(new
        {
            enabled = true,
            frequency = "daily",
            historyPeriods = 7,
            departments = new[] { "MARKETING", "SALES_CS" },
            instruction = "Tập trung vào kênh bán.",
        }), default));
        Ok(await new ChangeWidgetStatusHandler(_uow).Handle(new ChangeWidgetStatusCommand { Id = widget.Id, Status = "published" }, default));

        await _uow.Repository<AiProviderConnection>().AddAsync(new AiProviderConnection
        {
            Id = Guid.NewGuid(), Label = "Key Marketing", ProviderCode = "deepseek", DepartmentCode = "MARKETING", DefaultModel = "deepseek-chat",
        });
        await _uow.SaveChangesAsync();

        var ai = new FakeCompletion();
        var worker = new AiCommentaryWorker(_uow, _queryService, ai, new FakeProtector(), NullLogger<AiCommentaryWorker>.Instance);

        var plan = await worker.PlanAsync(today, maxTasks: 50, default);
        Assert.Equal((1, 2), (plan.WidgetsScanned, plan.TasksCreated));
        Assert.Equal(0, (await worker.PlanAsync(today, maxTasks: 50, default)).TasksCreated);

        var tasks = await _db.AiCommentaryTasks.AsNoTracking().Where(t => t.WidgetId == widget.Id).ToListAsync();
        Assert.All(tasks, t => Assert.Equal((yesterday.ToString("yyyy-MM-dd"), "pending"), (t.PeriodKey, t.Status)));

        foreach (var task in tasks)
        {
            await _db.Database.ExecuteSqlAsync($"UPDATE ai_commentary_tasks SET status = 'running', attempts = 1 WHERE id = {task.Id}");
            _db.ChangeTracker.Clear();
            await worker.ExecuteAsync(task.Id, default);
        }

        var done = await _db.AiCommentaryTasks.AsNoTracking().Where(t => t.WidgetId == widget.Id).ToDictionaryAsync(t => t.DepartmentCode);
        Assert.Equal("succeeded", done["MARKETING"].Status);
        Assert.Equal("skipped_no_ai", done["SALES_CS"].Status);
        Assert.Equal(1, ai.Calls);

        var request = ai.Requests.Single();
        Assert.Equal(("deepseek", "deepseek-chat", true), (request.Provider!.ProviderCode, request.Provider.Model, request.ThrowOnError));
        using var context = JsonDocument.Parse(request.ContextJson);
        var root = context.RootElement;
        Assert.Equal(yesterday.ToString("yyyy-MM-dd"), root.GetProperty("period").GetProperty("key").GetString());
        Assert.Equal(2, root.GetProperty("current").GetProperty("rows").GetArrayLength());
        Assert.Equal(yesterday.AddDays(-7).ToString("yyyy-MM-dd"), root.GetProperty("history").GetProperty("from").GetString());
        Assert.True(root.GetProperty("history").GetProperty("rows").GetArrayLength() >= 3);
        Assert.Equal("Tập trung vào kênh bán.", root.GetProperty("instruction").GetString());
        Assert.Contains("BẮT BUỘC", request.SystemPrompt);

        var saved = await _db.AiWidgetCommentaries.AsNoTracking().SingleAsync(c => c.WidgetId == widget.Id);
        Assert.Equal((done["MARKETING"].CommentaryId, "MARKETING", "daily"), ((Guid?)saved.Id, saved.DepartmentCode, saved.Frequency));
        Assert.Contains("Gợi ý cải thiện", saved.Commentary);
        Assert.NotNull(saved.HistoryJson);

        await _db.Database.ExecuteSqlAsync($"UPDATE ai_widget_commentaries SET period_from = {yesterday.AddDays(-1)} WHERE id = {saved.Id}");
        _db.ChangeTracker.Clear();
        var next = await worker.GenerateAsync(new CommentaryGenerationInput
        {
            WidgetId = widget.Id, WidgetName = widget.Name, WidgetType = "bar", ModelId = modelId, Spec = bar,
            Config = new AiCommentaryConfig { Enabled = true, Frequency = "daily", HistoryPeriods = 7 },
            Target = new CommentaryTarget(null, "MARKETING"),
            Period = AiCommentaryPeriods.LatestCompleted("daily", today, 7),
        }, default);
        Assert.NotNull(next.Content);
        Assert.Contains("Live 5 tối", ai.Requests.Last().ContextJson);
    }

    private sealed class FakeProtector : IAiCredentialProtector
    {
        public string Protect(string plainText) => plainText;
        public string? Unprotect(string? cipher) => cipher;
        public string Hint(string plainText) => plainText[^4..];
    }

    private sealed class FakeCompletion : IAiChatCompletionService
    {
        public List<AiChatCompletionRequest> Requests { get; } = [];
        public int Calls => Requests.Count;

        public Task<AiChatCompletionResult> CompleteAsync(AiChatCompletionRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return Task.FromResult(new AiChatCompletionResult
            {
                Model = request.Provider?.Model ?? "fake",
                ProviderCode = request.Provider?.ProviderCode,
                PromptTokens = 100,
                CompletionTokens = 50,
                Content = """
                    {"headline": "TikTok dẫn đầu", "highlights": ["TikTok 300"], "risks": [],
                     "improvements": [{"title": "Live 5 tối", "reason": "TikTok chiếm 71%", "action": "Live 5 tối/tuần", "priority": "high"},
                                      {"title": "Đẩy Shopee", "reason": "Shopee 120", "action": "Thêm voucher", "priority": "medium"}],
                     "followUp": null, "trend": "up"}
                    """,
            });
        }

        public Task<AiProviderTestResult> TestAsync(AiChatProviderOptions provider, CancellationToken ct = default) => throw new NotSupportedException();

        public AiEnvironmentFallbackInfo EnvironmentInfo => new();
    }

    private sealed class SingleMediator(IModelQueryService queryService) : IMediator
    {
        public Task<TResponse> Send<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest<TResponse>
            => request is GetFieldValuesQuery q
                ? (Task<TResponse>)(object)new GetFieldValuesHandler(queryService).Handle(q, cancellationToken)
                : throw new NotSupportedException(typeof(TRequest).Name);
    }
}
