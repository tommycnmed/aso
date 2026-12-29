using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Persistence.Contexts;
using AppCore.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public sealed class PostgresFactAttribute : FactAttribute
{
    public static readonly string? ConnectionString = Environment.GetEnvironmentVariable("DD_TEST_PG");

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
            Skip = "Đặt DD_TEST_PG để chạy test tích hợp PostgreSQL.";
    }
}

public sealed class ModelQueryPostgresTests : IAsyncLifetime
{
    private readonly string _tenant = "it-" + Guid.NewGuid().ToString("N")[..12];
    private readonly Guid _orders = Guid.NewGuid();
    private readonly Guid _products = Guid.NewGuid();
    private ApplicationDbContext _db = null!;

    private QueryExecutionContext Ctx => new() { TenantId = _tenant, Today = new DateOnly(2026, 10, 20) };

    private static long EpochMs(int y, int m, int d, int hour = 10)
        => new DateTimeOffset(y, m, d, hour, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds();

    public async Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        _db = new ApplicationDbContext(options);

        var rows = new List<(Guid Dataset, string ExternalId, object Payload, bool Deleted)>
        {
            (_orders, "o1", new { order_id = "o1", amount = "1.200.000", discount = 200000, status = "PAID", shop = "Shop A", product_id = "p1", created_at = EpochMs(2026, 10, 1) }, false),
            (_orders, "o2", new { order_id = "o2", amount = 500000, discount = "", status = "PAID", shop = "Shop B", product_id = "p2", created_at = EpochMs(2026, 10, 1, 23) }, false),
            (_orders, "o3", new { order_id = "o3", amount = "abc", status = "PAID", shop = "Shop A", product_id = "p1", created_at = EpochMs(2026, 10, 2) }, false),
            (_orders, "o4", new { order_id = "o4", amount = 9_999_999, status = "CANCELLED", shop = "Shop C", product_id = "p2", created_at = EpochMs(2026, 10, 2) }, false),
            (_orders, "o5", new { order_id = "o5", amount = 300000, status = "PAID", shop = "Shop C", product_id = "p3", created_at = EpochMs(2026, 10, 15) }, false),
            (_orders, "o6", new { order_id = "o6", amount = 7_000_000, status = "PAID", shop = "Shop A", product_id = "p1", created_at = EpochMs(2026, 10, 15) }, true),
            (_orders, "o7", new { order_id = "o7", amount = 400000, status = "PAID", shop = "Shop B", product_id = "p2", created_at = EpochMs(2026, 9, 10) }, false),
            (_products, "p1", new { id = "p1", category = "Mỹ phẩm" }, false),
            (_products, "p2", new { id = "p2", category = "Gia dụng" }, false),
        };

        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var (dataset, externalId, payload, deleted) in rows)
        {
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                VALUES (gen_random_uuid(), @dataset, @connection, @external, @payload::jsonb, now(), false, now(), @deleted, @tenant)
                """, connection);
            cmd.Parameters.AddWithValue("dataset", dataset);
            cmd.Parameters.AddWithValue("connection", Guid.Empty);
            cmd.Parameters.AddWithValue("external", externalId);
            cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(payload));
            cmd.Parameters.AddWithValue("deleted", deleted);
            cmd.Parameters.AddWithValue("tenant", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var other = new NpgsqlCommand("""
            INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
            VALUES (gen_random_uuid(), @dataset, @connection, 'x1', '{"amount": 123456789, "status": "PAID"}'::jsonb, now(), false, now(), false, @tenant)
            """, connection);
        other.Parameters.AddWithValue("dataset", _orders);
        other.Parameters.AddWithValue("connection", Guid.Empty);
        other.Parameters.AddWithValue("tenant", _tenant + "-other");
        await other.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand("DELETE FROM raw_ingest_records WHERE tenant_id IN (@t, @t || '-other')", connection);
        cmd.Parameters.AddWithValue("t", _tenant);
        await cmd.ExecuteNonQueryAsync();
        await _db.DisposeAsync();
    }

    private ModelCompileInput Input(params MetricInfo[] metrics) => new()
    {
        Definition = new DataModelDefinition
        {
            Sources = [new() { Alias = "o", DatasetId = _orders }, new() { Alias = "p", DatasetId = _products }],
            Joins = [new() { Alias = "p", On = [["o.product_id", "p.product_id"]] }],
            Steps =
            [
                new() { Type = "filter", Expr = "o.status != 'CANCELLED'" },
                new() { Type = "calc", Key = "net_revenue", Expr = "o.amount - o.discount", DataType = "money" },
                new() { Type = "calc", Key = "order_day", Expr = "DATE(o.created_at)", DataType = "date" },
            ],
            Output =
            [
                new() { Key = "order_day", Role = "time" },
                new() { Key = "o.shop", Role = "dimension" },
                new() { Key = "p.category", Role = "dimension" },
                new() { Key = "o.order_id", Role = "id" },
                new() { Key = "o.amount", Role = "measure" },
                new() { Key = "net_revenue", Role = "measure" },
            ],
        },
        DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>
        {
            [_orders] =
            [
                new() { Key = "order_id", JsonPath = "order_id", Label = "Mã đơn", DataType = "text" },
                new() { Key = "amount", JsonPath = "amount", Label = "Tiền", DataType = "money", Locale = "vi" },
                new() { Key = "discount", JsonPath = "discount", Label = "Giảm", DataType = "money", OnError = "default", DefaultValue = "0" },
                new() { Key = "status", JsonPath = "status", Label = "Trạng thái", DataType = "enum" },
                new() { Key = "shop", JsonPath = "shop", Label = "Shop", DataType = "text" },
                new() { Key = "product_id", JsonPath = "product_id", Label = "Mã SP", DataType = "text" },
                new() { Key = "created_at", JsonPath = "created_at", Label = "Ngày tạo", DataType = "datetime" },
            ],
            [_products] =
            [
                new() { Key = "product_id", JsonPath = "id", Label = "Mã SP", DataType = "text" },
                new() { Key = "category", JsonPath = "category", Label = "Ngành hàng", DataType = "text" },
            ],
        },
        Metrics = metrics,
    };

    private async Task<ModelQueryRows> Run(QuerySpec spec, ModelCompileInput? input = null)
    {
        var compiled = ModelQueryCompiler.Compile(input ?? Input(), spec, Ctx);
        return await new ModelQueryExecutor(_db).ExecuteAsync(compiled, TimeSpan.FromSeconds(10));
    }

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    [PostgresFact]
    public async Task Kpi_sums_valid_values_and_skips_cancelled_deleted_and_other_tenants()
    {
        var result = await Run(new QuerySpec { Measures = [new() { Field = "o.amount", Key = "gmv" }, new() { Field = "net_revenue" }] });

        Assert.Equal(2_400_000m, result.Rows.Single()[0]);
        Assert.Equal(2_200_000m, result.Rows.Single()[1]);
    }

    [PostgresFact]
    public async Task Daily_series_uses_vietnam_dates()
    {
        var result = await Run(new QuerySpec
        {
            Dimensions = [new() { Field = "order_day", Grain = "day" }],
            Measures = [new() { Field = "o.order_id", Agg = "count", Key = "orders" }],
            Filters = [new() { Field = "order_day", Op = "between", Value = Json(new[] { "2026-10-01", "2026-10-31" }) }],
        });

        Assert.Equal(
            [(new DateOnly(2026, 10, 1), 2L), (new DateOnly(2026, 10, 2), 1L), (new DateOnly(2026, 10, 15), 1L)],
            result.Rows.Select(r => ((DateOnly)r[0]!, (long)r[1]!)).ToList());
        Assert.Equal(3, result.Total);
    }

    [PostgresFact]
    public async Task Breakdown_top_one_groups_remaining_as_others()
    {
        var result = await Run(new QuerySpec
        {
            Breakdown = new() { Field = "o.shop", Top = 1 },
            Measures = [new() { Field = "o.amount" }],
            Sort = [new() { Field = "o.amount", Dir = "desc" }],
        });

        var byShop = result.Rows.ToDictionary(r => (string)r[0]!, r => (decimal)r[1]!);
        Assert.Equal(2, byShop.Count);
        Assert.Equal(1_200_000m, byShop["Shop A"]);
        Assert.Equal(1_200_000m, byShop["Khác"]);
    }

    [PostgresFact]
    public async Task Left_join_brings_category_and_keeps_unmatched_rows()
    {
        var result = await Run(new QuerySpec
        {
            Dimensions = [new() { Field = "p.category" }],
            Measures = [new() { Field = "o.order_id", Agg = "count", Key = "orders" }],
        });

        var byCategory = result.Rows.ToDictionary(r => (string?)r[0] ?? "(trống)", r => (long)r[1]!);
        Assert.Equal(2, byCategory["Mỹ phẩm"]);
        Assert.Equal(2, byCategory["Gia dụng"]);
        Assert.Equal(1, byCategory["(trống)"]);
    }

    [PostgresFact]
    public async Task Rows_mode_pages_and_counts_total()
    {
        var result = await Run(new QuerySpec
        {
            Dimensions = [new() { Field = "o.order_id" }, new() { Field = "o.amount" }],
            Filters = [new() { Field = "o.shop", Op = "in", Value = Json(new[] { "Shop A", "Shop B" }) }],
            Sort = [new() { Field = "o.order_id" }],
            Limit = 2,
            Offset = 1,
        });

        Assert.Equal(["o2", "o3"], result.Rows.Select(r => (string)r[0]!));
        Assert.Null(result.Rows[1][1]);
        Assert.Equal(4, result.Total);
    }

    [PostgresFact]
    public async Task Previous_period_comparison_returns_last_month()
    {
        var result = await Run(new QuerySpec
        {
            Measures = [new() { Field = "o.amount" }],
            Filters = [new() { Field = "order_day", Op = "relative", Value = Json("this_month") }],
            Comparison = new(),
        });

        Assert.Equal(2_000_000m, result.Rows.Single()[0]);
        Assert.Equal(400_000m, result.ComparisonRows!.Single()[0]);
    }

    [PostgresFact]
    public async Task Metric_ratio_and_contains_filter()
    {
        var aov = new MetricInfo { Code = "aov", Label = "AOV", Expression = "RATIO(SUM(o.amount), COUNT_DISTINCT(o.order_id))" };
        var result = await Run(new QuerySpec
        {
            Measures = [new() { Metric = "aov" }],
            Filters = [new() { Field = "o.shop", Op = "contains", Value = Json("shop a") }],
        }, Input(aov));

        Assert.Equal(600_000m, Math.Round((decimal)result.Rows.Single()[0]!, 2));
    }

    [PostgresFact]
    public async Task Statement_timeout_is_enforced()
    {
        var query = new CompiledQuery
        {
            Mode = QueryModes.Rows,
            Main = new CompiledStatement("SELECT pg_sleep(3)", []),
            Count = new CompiledStatement("SELECT 1::bigint", []),
        };
        await Assert.ThrowsAsync<ModelQueryTimeoutException>(
            () => new ModelQueryExecutor(_db).ExecuteAsync(query, TimeSpan.FromSeconds(1)));
    }

    [PostgresFact]
    public async Task Transaction_is_read_only()
    {
        var query = new CompiledQuery
        {
            Mode = QueryModes.Rows,
            Main = new CompiledStatement("DELETE FROM raw_ingest_records WHERE tenant_id = @p0 RETURNING 1",
                [new KeyValuePair<string, object>("@p0", _tenant)]),
            Count = new CompiledStatement("SELECT 1::bigint", []),
        };
        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => new ModelQueryExecutor(_db).ExecuteAsync(query, TimeSpan.FromSeconds(5)));
        Assert.Equal("25006", ex.SqlState);

        var still = await Run(new QuerySpec { Measures = [new() { Field = "o.order_id", Agg = "count", Key = "n" }] });
        Assert.Equal(5L, still.Rows.Single()[0]);
    }
}
