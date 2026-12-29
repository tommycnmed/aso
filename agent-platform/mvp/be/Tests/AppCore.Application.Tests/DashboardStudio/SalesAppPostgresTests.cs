using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Sales;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Tests.DataStudio;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Infrastructure.Persistence.Contexts;
using AppCore.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Collections.Concurrent;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class SalesAppPostgresTests : IAsyncLifetime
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
        public string UserId { get; } = Guid.NewGuid().ToString();
        public string UserName => "seed-test";
        public Task<List<string>> GetUserRoles() => Task.FromResult(new List<string> { "tenant_admin" });
    }

    private sealed class NoCache : ICacheService
    {
        public T? Get<T>(string key) => default;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);
        public void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) { }
        public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) => Task.CompletedTask;
        public void Remove(string key) { }
        public Task RemoveAsync(string key) => Task.CompletedTask;
        public void RemoveByPrefix(string prefixKey) { }
        public Task RemoveByPrefixAsync(string prefixKey) => Task.CompletedTask;
        public bool Exists(string key) => false;
        public Task<bool> ExistsAsync(string key) => Task.FromResult(false);
        public Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration) => Task.FromResult(true);
        public Task ReleaseLockAsync(string key) => Task.CompletedTask;
    }

    private static readonly JsonSerializerOptions QueryJson = new(JsonSerializerDefaults.Web);
    private const string LarkBase = "bt_Z9ucbROT8aQW8jsYvsXlcAmngWd";

    private static readonly Dictionary<string, string[]> OptionValues = new()
    {
        ["Team"] = ["Team TikTok", "Team Shopee", "Team TikTok"],
        ["Loại"] = ["Nhật kí", "Kế hoạch", "Nhật kí"],
        ["Kết quả"] = ["Thành công", "Chưa đi", "Thành công"],
        ["Trạng thái"] = ["Đang hợp tác", "Đã chốt", "Tiềm năng"],
    };

    private static object[] LarkRows(SalesDatasetSpec spec) => Enumerable.Range(0, 3).Select(i =>
    {
        var row = new Dictionary<string, object?>();
        foreach (var f in spec.Fields)
        {
            var url = f.JsonPath.EndsWith(".link", StringComparison.Ordinal);
            var column = f.JsonPath[3..f.JsonPath.IndexOf("']", StringComparison.Ordinal)];
            row[column] = url ? new { link = $"https://example.com/{i}", text = "Mở" }
                : f.DisplayType == "person" ? Person(i % 2 == 0 ? "Vy Thế" : "Phương Anh")
                : f.DisplayType == "option" ? (OptionValues.TryGetValue(column, out var values) ? values[i] : $"{column} {i % 2}")
                : f.DataType switch
                {
                    "money" or "integer" => (i + 1) * 1000,
                    "decimal" or "percent" => (i + 1) / 10.0,
                    "date" or "datetime" => Ms(2026, 9, 1 + i * 10),
                    "boolean" => i % 2 == 0,
                    _ => $"{column} {i}",
                };
        }
        return (object)row;
    }).ToArray();

    private readonly string _tenant = "it-" + Guid.NewGuid().ToString("N")[..12];
    private FakeTenant _tenantContext = null!;
    private FakeUser _user = null!;
    private ApplicationDbContext _db = null!;
    private ApplicationUnitOfWork _uow = null!;
    private ModelQueryService _queryService = null!;

    private static object[] Person(string name) => [new { id = "ou_" + name.Length, name, en_name = name, email = "" }];

    private static object[] Link(string text) => [new { text, type = "text", table_id = "tblX", text_arr = new[] { text }, record_ids = new[] { "rec1" } }];

    private static long Ms(int y, int m, int d) => new DateTimeOffset(y, m, d, 0, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds();

    private static long Sec(int y, int m, int d, int h = 10) => new DateTimeOffset(y, m, d, h, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeSeconds();

    public async Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        _tenantContext = new FakeTenant(_tenant);
        _user = new FakeUser();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        _db = new ApplicationDbContext(options, _user, _tenantContext);
        _uow = new ApplicationUnitOfWork(_db, _tenantContext);
        _queryService = new ModelQueryService(_uow, new ModelQueryExecutor(_db), new NoCache(), _tenantContext,
            NullLogger<ModelQueryService>.Instance);

        var lark = Guid.NewGuid();
        var push = Guid.NewGuid();
        var data = SalesAppCatalog.Datasets.Where(d => d.LarkTableId is not null)
            .Select(d => (Lark(d.LarkTableId!), "SAL-01 / " + d.NameSuffix, "lark_table", lark, LarkRows(d)))
            .ToList();
        data.AddRange(new List<(string Code, string Name, string Kind, Guid Connection, object[] Rows)>
        {
            ("tiktok:orders", "tiktok / orders", "external_json", push,
            [
                new { id = "o1", status = "COMPLETED", create_time = Sec(2026, 3, 1), user_id = "u1", is_cod = true, payment = new { total_amount = "148382", shipping_fee = "20000", seller_discount = "5000", currency = "VND" }, payment_method_name = "Cash on delivery", delivery_type = "HOME_DELIVERY", shipping_provider = "J&T Express" },
                new { id = "o2", status = "COMPLETED", create_time = Sec(2026, 3, 2), user_id = "u1", is_cod = false, payment = new { total_amount = "186000", shipping_fee = "0", seller_discount = "0", currency = "VND" }, payment_method_name = "MoMo", delivery_type = "HOME_DELIVERY", shipping_provider = "J&T Express" },
                new { id = "o3", status = "CANCELLED", create_time = Sec(2026, 4, 1), user_id = "u2", is_cod = true, payment = new { total_amount = "190300", shipping_fee = "15000", seller_discount = "0", currency = "VND" }, payment_method_name = "Cash on delivery", delivery_type = "HOME_DELIVERY", shipping_provider = "Viettel Post VTP" },
            ]),
            ("tiktok:live_performance", "tiktok / live_performance", "external_json", push,
            [
                new { id = "l1", title = "Live sale 9.9", username = "lilyfresh_vesinhphunu", start_time = Sec(2026, 9, 9, 20).ToString(), end_time = Sec(2026, 9, 9, 22).ToString(), sales_performance = new { gmv = new { amount = "12500000", currency = "VND" }, customers = 40, items_sold = 55, sku_orders = 48, click_to_order_rate = "3.50%" } },
                new { id = "l2", title = "Live tối", username = "khobimhappy", start_time = Sec(2026, 9, 10, 20).ToString(), end_time = Sec(2026, 9, 10, 21).ToString(), sales_performance = new { gmv = new { amount = "0", currency = "VND" }, customers = 0, items_sold = 0, sku_orders = 0, click_to_order_rate = "0.00%" } },
            ]),
            ("tiktok:live_product_performance", "tiktok / live_product_performance", "external_json", push,
            [
                new { id = "p1", name = "Muối Vệ Sinh Phụ Nữ LilyFresh", live_id = "l1", sales = new { direct_gmv = new { amount = "9000000", currency = "VND" }, items_sold = 40, customers = 30, sku_orders = 35 }, traffic = new { ctr = "4.10%", produt_clicks = 900, product_impressions = 22000, add_to_cart_count = 120 } },
            ]),
            ("tiktok:video_performance", "tiktok / video_performance", "external_json", push,
            [
                new { id = "v1", title = "Review muối vệ sinh", username = "phuong.suckhoe", stat_date = "2026-09-11", video_post_time = "2022-10-10 19:27:53", views = 1200, likes = 80, comments = 5, shares = 3, gmv = new { amount = "350000", currency = "VND" }, items_sold = 2, creator = new { nick_name = "Phương" }, click_through_rate = "1.20%", video_finish_rate = "35.00%" },
                new { id = "v2", title = "Unbox", username = "tengtengtv1", stat_date = "2026-09-27", video_post_time = "2022-06-29 09:12:23", views = 300, likes = 10, comments = 0, shares = 0, gmv = new { amount = "0.00", currency = "VND" }, items_sold = 0, creator = new { nick_name = "Teng" }, click_through_rate = "0.00%", video_finish_rate = "20.00%" },
            ]),
            ("tiktok:product_performance", "tiktok / product_performance", "external_json", push,
            [
                new { id = "1730639835742374330", stat_date = "2026-09-01", total_performance = new { gmv = new { amount = "2500000.00", currency = "VND" }, orders = 9, items_sold = 11, ctr = "2.10%", product_clicks = 300, product_impressions = 14000 } },
                new { id = "1730639835742374330", stat_date = "2026-09-02", total_performance = new { gmv = new { amount = "1500000.00", currency = "VND" }, orders = 5, items_sold = 6, ctr = "1.90%", product_clicks = 200, product_impressions = 10000 } },
            ]),
            ("tiktok:products", "tiktok / products", "external_json", push,
            [
                new { id = "1730639835742374330", title = "[GIẢM GIÁ 15/8] Bộ Muối Vệ Sinh LilyFresh", status = "ACTIVATE", create_time = 1722193243, skus = new[] { new { id = "s1", seller_sku = "LF-100", price = new { currency = "VND", tax_exclusive_price = "321000" } } } },
                new { id = "1730642453836499386", title = "Bộ Muối Vệ Sinh LilyFresh 100ml", status = "DRAFT", create_time = 1781931423, skus = new[] { new { id = "s2", seller_sku = "LF-200", price = new { currency = "VND", tax_exclusive_price = "230000" } } } },
            ]),
        });

        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var (code, name, kind, connectionId, rows) in data)
        {
            var datasetId = Guid.NewGuid();
            await _uow.Repository<DataDataset>().AddAsync(new DataDataset
            {
                Id = datasetId,
                ConnectionId = connectionId,
                Code = code,
                Name = name,
                Kind = kind,
                ExternalRef = kind == "lark_table" ? code.Replace('_', ':') : code,
                RowCount = rows.Length,
                LastSyncStatus = "success",
            });
            var i = 0;
            foreach (var row in rows)
            {
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                    VALUES (gen_random_uuid(), @dataset, @connection, @external, @payload::jsonb, now(), false, now(), false, @tenant)
                    """, connection);
                cmd.Parameters.AddWithValue("dataset", datasetId);
                cmd.Parameters.AddWithValue("connection", connectionId);
                cmd.Parameters.AddWithValue("external", $"{code}-{i++}");
                cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(row));
                cmd.Parameters.AddWithValue("tenant", _tenant);
                await cmd.ExecuteNonQueryAsync();
            }
        }
        await _uow.SaveChangesAsync();

        static string Lark(string table) => $"{LarkBase}_{table}";
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[]
                 {
                     "db_app_role_page_perms", "db_app_role_members", "db_app_roles", "db_menu_nodes", "db_dashboard_versions",
                     "db_dashboard_filters", "db_dashboard_items", "db_dashboards", "db_widgets", "db_apps",
                     "dh_metrics", "dh_data_model_fields", "dh_data_model_versions", "dh_data_models", "dh_dependencies",
                     "dh_dataset_fields", "dataset_department_assignments", "raw_ingest_records", "data_datasets",
                 })
        {
            await using var cmd = new NpgsqlCommand($"DELETE FROM {table} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
        await _db.DisposeAsync();
    }

    private static T Ok<T>(BaseResult<T> result)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
        return result.Data;
    }

    private async Task<TabularResult> RunAsync(string widgetCode, Func<QuerySpec, QuerySpec>? change = null)
    {
        var widget = await _db.Widgets.AsNoTracking().SingleAsync(w => w.TenantId == _tenant && w.Code == widgetCode);
        var spec = JsonSerializer.Deserialize<QuerySpec>(widget.QueryJson!, QueryJson)!;
        return Ok(await _queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = widget.ModelId!.Value,
            Spec = change is null ? spec : change(spec),
            IsAdmin = true,
        }, default));
    }

    private static decimal Num(object? value) => Convert.ToDecimal(value);

    [PostgresFact]
    public async Task Seeds_sales_app_on_real_shaped_datasets()
    {
        var seeded = await SalesAppSeeder.EnsureAsync(_uow, _user, _queryService, _tenantContext, default);
        Assert.True(seeded.Issues.Count == 0, string.Join(Environment.NewLine, seeded.Issues));
        Assert.Equal(SalesAppCatalog.Datasets.Count, seeded.DatasetsFound);
        Assert.Equal(SalesAppCatalog.Datasets.Sum(d => d.Fields.Count), seeded.FieldsAdded);
        Assert.Equal(SalesAppCatalog.Models.Count, seeded.ModelsCreated);
        Assert.Equal(SalesAppCatalog.Widgets.Count, seeded.WidgetsCreated);
        Assert.Equal(SalesAppCatalog.Pages.Count, seeded.DashboardsCreated);
        Assert.True(seeded.MenuCreated);

        foreach (var widget in SalesAppCatalog.Widgets)
            await RunAsync(widget.Code);

        var contacts = await RunAsync("sal01_kpi_bk_contacts");
        Assert.Equal(6000m, Num(contacts.Rows[0][0]));
        Assert.Null(contacts.Comparison);
        var withRange = await RunAsync("sal01_kpi_bk_contacts", s => s with
        {
            Filters = [.. s.Filters, .. DashboardFilterMerger.ToClauses("date_range", "r.report_date",
                JsonSerializer.SerializeToElement(new[] { "2026-09-11", "2026-09-21" }))],
        });
        Assert.Equal(5000m, Num(withRange.Rows[0][0]));
        Assert.Equal(1000m, Num(withRange.Comparison!.Rows[0][0]));

        Assert.Equal(2, (await RunAsync("sal01_tbl_kpi_tiktok")).Rows.Count);
        Assert.Empty((await RunAsync("sal01_tbl_kpi_zalo")).Rows);
        Assert.Equal(2m, Num((await RunAsync("sal01_kpi_routes_trips")).Rows[0][0]));
        var gauge = await RunAsync("sal01_gauge_routes_success");
        Assert.Equal(2m, Num(gauge.Rows[0][0]));
        Assert.Single((await RunAsync("sal01_tbl_routes_plan")).Rows);
        Assert.Equal(3m, Num((await RunAsync("sal01_kpi_customers_total")).Rows[0][0]));
        Assert.Equal(1m, Num((await RunAsync("sal01_kpi_customers_active")).Rows[0][0]));
        Assert.Equal(2m, Num((await RunAsync("sal01_kpi_customers_focus")).Rows[0][0]));

        Assert.Equal(12500000m, Num((await RunAsync("sal01_kpi_live_gmv")).Rows[0][0]));
        Assert.Equal(2m, Num((await RunAsync("sal01_kpi_bk_sold")).Rows[0][0]));
        Assert.Equal(350000m, Num((await RunAsync("sal01_kpi_bk_revenue")).Rows[0][0]));
        Assert.Equal(3, (await RunAsync("sal01_tbl_orders")).Rows.Count);

        var liveGmv = await _db.Widgets.AsNoTracking().SingleAsync(w => w.TenantId == _tenant && w.Code == "sal01_kpi_live_gmv");
        Assert.Contains("Dữ liệu lấy từ TikTok Shop › Hiệu quả livestream", liveGmv.VisualJson);
        var kpiTable = await _db.Widgets.AsNoTracking().SingleAsync(w => w.TenantId == _tenant && w.Code == "sal01_tbl_kpi_tiktok");
        Assert.Contains("Dữ liệu lấy từ Lark (wiki SAL-01) › 5.1. KPI hàng tháng", kpiTable.VisualJson);

        var report = await _db.DynamicDashboards.AsNoTracking()
            .SingleAsync(d => d.TenantId == _tenant && d.Code == SalesAppCatalog.PageBookingReport);
        var draft = DashboardDraft.Parse(report.DraftLayoutJson);
        Assert.Equal(6, draft.Filters.Count);
        var staff = draft.Filters.Single(f => f.Key == "nhan_su");
        Assert.NotNull(staff.OptionsSource?.ModelId);
        Assert.Contains(staff.Mappings, m => m.Field == "r.staff");
        Assert.Contains(staff.Mappings, m => m.Ignore);

        var app = await _db.DashboardApps.AsNoTracking().SingleAsync(a => a.TenantId == _tenant && a.Code == SalesAppCatalog.AppCode);
        Assert.Equal("published", app.Status);
        Assert.Equal(["SALES_CS"], app.DepartmentCodes);
        var menu = await _db.MenuNodes.AsNoTracking().Where(n => n.TenantId == _tenant && n.AppId == app.Id).ToListAsync();
        Assert.Equal(SalesAppCatalog.Pages.Count, menu.Count(n => n.NodeType == "dashboard"));
        var analysis = menu.Single(n => n.Title == "Phân tích khách hàng");
        Assert.Equal(3, (int)analysis.Level);
        Assert.Equal("Báo cáo vận hành", menu.Single(n => n.Id == analysis.ParentId).Title);

        Assert.True(await _db.DatasetDepartmentAssignments.AsNoTracking()
            .CountAsync(a => a.TenantId == _tenant && a.DepartmentCode == "SALES_CS") == SalesAppCatalog.Datasets.Count);

        var again = await SalesAppSeeder.EnsureAsync(_uow, _user, _queryService, _tenantContext, default);
        Assert.Empty(again.Issues);
        Assert.Equal(0, again.FieldsAdded + again.ModelsCreated + again.WidgetsCreated + again.DashboardsCreated);
        Assert.False(again.MenuCreated);
        Assert.Equal(SalesAppCatalog.Pages.Count, again.DashboardsSkipped);
    }

    [PostgresFact]
    public async Task Missing_datasets_are_reported_and_filled_on_rerun()
    {
        var orders = await _db.DataDatasets.SingleAsync(d => d.TenantId == _tenant && d.Code == "tiktok:orders");
        orders.IsDeleted = true;
        await _db.SaveChangesAsync();

        var first = await SalesAppSeeder.EnsureAsync(_uow, _user, _queryService, _tenantContext, default);
        Assert.Contains(first.Issues, i => i.Contains("tiktok / orders"));
        Assert.False(first.MenuCreated);
        Assert.False(await _db.DynamicDashboards.AnyAsync(d => d.TenantId == _tenant && d.Code == SalesAppCatalog.PageOrders));

        orders.IsDeleted = false;
        await _db.SaveChangesAsync();
        var second = await SalesAppSeeder.EnsureAsync(_uow, _user, _queryService, _tenantContext, default);
        Assert.Empty(second.Issues);
        Assert.True(second.MenuCreated);
        Assert.True(await _db.DynamicDashboards.AnyAsync(d => d.TenantId == _tenant && d.Code == SalesAppCatalog.PageOrders));
    }
}
