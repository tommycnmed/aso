using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Wrappers;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public class ModelQueryCompilerTests
{
    private static readonly Guid OrdersId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProductsId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly QueryExecutionContext Ctx = new()
    {
        TenantId = "tenant-1",
        Today = new DateOnly(2026, 10, 20),
    };

    private static ModelCompileInput Input(DataModelDefinition? definition = null, params MetricInfo[] metrics) => new()
    {
        Definition = definition ?? OrdersModel(),
        DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>
        {
            [OrdersId] =
            [
                new() { Key = "order_id", JsonPath = "order_id", Label = "Mã đơn", DataType = "text" },
                new() { Key = "amount", JsonPath = "$.payment.total", Label = "Tổng tiền", DataType = "money", Locale = "vi" },
                new() { Key = "discount", JsonPath = "discount", Label = "Giảm giá", DataType = "money", OnError = "default", DefaultValue = "0" },
                new() { Key = "status", JsonPath = "status", Label = "Trạng thái", DataType = "enum" },
                new() { Key = "shop_name", JsonPath = "$['Tên shop']", Label = "Shop", DataType = "text", SemanticTag = "shop" },
                new() { Key = "product_id", JsonPath = "product_id", Label = "Mã SP", DataType = "text" },
                new() { Key = "created_at", JsonPath = "created_at", Label = "Ngày tạo", DataType = "datetime", DateFormat = "epoch_ms" },
                new() { Key = "sub_tenant_id", JsonPath = "sub_tenant_id", Label = "Công ty con", DataType = "text" },
            ],
            [ProductsId] =
            [
                new() { Key = "product_id", JsonPath = "id", Label = "Mã SP", DataType = "text" },
                new() { Key = "category", JsonPath = "category", Label = "Ngành hàng", DataType = "text" },
            ],
        },
        Metrics = metrics,
        ModelVersion = 3,
    };

    private static DataModelDefinition OrdersModel() => new()
    {
        Sources = [new() { Alias = "o", DatasetId = OrdersId }, new() { Alias = "p", DatasetId = ProductsId }],
        Joins = [new() { Type = "left", Alias = "p", On = [["o.product_id", "p.product_id"]] }],
        Steps =
        [
            new() { Type = "filter", Expr = "o.status != 'CANCELLED'" },
            new() { Type = "calc", Key = "net_revenue", Expr = "o.amount - o.discount", DataType = "money" },
            new() { Type = "calc", Key = "order_day", Expr = "DATE(o.created_at)", DataType = "date" },
        ],
        Output =
        [
            new() { Key = "order_day", Role = "time", Label = "Ngày đặt" },
            new() { Key = "o.shop_name", Role = "dimension" },
            new() { Key = "p.category", Role = "dimension" },
            new() { Key = "o.order_id", Role = "id" },
            new() { Key = "net_revenue", Role = "measure", Label = "Doanh thu thuần", DefaultAgg = "sum", Format = "money:VND" },
            new() { Key = "o.created_at", Role = "time" },
        ],
        RowSecurity = new() { SubTenantField = "o.sub_tenant_id" },
    };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    private static object? Param(CompiledStatement statement, Func<object, bool> predicate)
        => statement.Parameters.Select(p => p.Value).FirstOrDefault(predicate);

    [Fact]
    public void Base_query_filters_tenant_dataset_and_soft_delete_for_every_source()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx);
        var sql = q.Main.Sql;

        Assert.Contains("FROM raw_ingest_records AS \"s_o\"", sql);
        Assert.Contains("LEFT JOIN raw_ingest_records AS \"s_p\" ON \"s_p\".tenant_id = @p0", sql);
        Assert.Contains("\"s_o\".tenant_id = @p0", sql);
        Assert.Contains("\"s_o\".is_deleted = false", sql);
        Assert.Contains("\"s_p\".is_deleted = false", sql);
        Assert.Equal("tenant-1", q.Main.Parameters[0].Value);
        Assert.Contains(q.Main.Parameters, p => p.Value is Guid g && g == OrdersId);
        Assert.Contains(q.Main.Parameters, p => p.Value is Guid g && g == ProductsId);
    }

    [Fact]
    public void Fields_are_read_through_safe_cast_functions_and_json_paths()
    {
        var sql = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx).Main.Sql;

        Assert.Contains("dh_try_numeric((\"s_o\".payload -> 'payment' -> 'total'), 'vi')", sql);
        Assert.Contains("COALESCE(dh_try_numeric((\"s_o\".payload -> 'discount'), 'auto'), @p", sql);
        Assert.Contains("dh_try_timestamptz((\"s_o\".payload -> 'created_at'), 'epoch_ms', 'Asia/Ho_Chi_Minh')", sql);
        Assert.Contains("dh_try_text((\"s_o\".payload -> 'Tên shop'))", sql);
    }

    [Fact]
    public void Model_filter_step_literals_are_parameters()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx);
        Assert.DoesNotContain("CANCELLED", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => (p.Value as string) == "CANCELLED");
    }

    [Fact]
    public void Row_security_by_sub_tenant_is_applied_only_when_context_is_restricted()
    {
        var open = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx);
        Assert.DoesNotContain("sub_tenant_id", open.Main.Sql);

        var restricted = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] },
            Ctx with { SubTenantId = "st-9" });
        Assert.Contains("(dh_try_text((\"s_o\".payload -> 'sub_tenant_id')))::text = @p", restricted.Main.Sql);
        Assert.Contains(restricted.Main.Parameters, p => (p.Value as string) == "st-9");
    }

    [Fact]
    public void Kpi_query_has_no_group_by_and_returns_single_row_count()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx);

        Assert.Equal(QueryModes.Aggregate, q.Mode);
        Assert.Contains("SELECT SUM(b.\"c4\") AS \"m0\" FROM b", q.Main.Sql);
        Assert.DoesNotContain("GROUP BY", q.Main.Sql.Split("FROM b").Last());
        Assert.Equal("SELECT 1::bigint", q.Count.Sql);
        Assert.Equal("money", q.Columns.Single().Type);
        Assert.Equal("Doanh thu thuần", q.Columns.Single().Label);
    }

    [Fact]
    public void Line_chart_by_day_groups_by_ordinal_and_orders_by_time()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "order_day", Grain = "day" }],
            Measures = [new() { Field = "net_revenue" }],
        }, Ctx);

        Assert.Contains("DATE_TRUNC('day', b.\"c0\")::date AS \"d0\"", q.Main.Sql);
        Assert.Contains("GROUP BY 1 ORDER BY 1 ASC NULLS LAST LIMIT 1000 OFFSET 0", q.Main.Sql);
        Assert.Contains("SELECT COUNT(*) FROM (SELECT", q.Count.Sql);
        Assert.Equal(["order_day", "net_revenue"], q.Columns.Select(c => c.Key));
    }

    [Fact]
    public void Datetime_grain_by_month_converts_to_local_date()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "o.created_at", Grain = "month" }],
            Measures = [new() { Field = "o.order_id", Agg = "count_distinct", Key = "orders" }],
        }, Ctx);

        Assert.Contains("(DATE_TRUNC('month', b.\"c5\", 'Asia/Ho_Chi_Minh') AT TIME ZONE 'Asia/Ho_Chi_Minh')::date", q.Main.Sql);
        Assert.Contains("COUNT(DISTINCT b.\"c3\") AS \"m0\"", q.Main.Sql);
        Assert.Equal("date", q.Columns[0].Type);
        Assert.Equal("integer", q.Columns[1].Type);
    }

    [Fact]
    public void Bar_chart_with_breakdown_top_n_groups_others()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "p.category" }],
            Breakdown = new() { Field = "o.shop_name", Top = 5 },
            Measures = [new() { Field = "net_revenue" }],
        }, Ctx);

        Assert.Contains("top_b AS (SELECT b.\"c1\" AS v FROM b WHERE b.\"c1\" IS NOT NULL GROUP BY 1 ORDER BY SUM(b.\"c4\") DESC NULLS LAST LIMIT 5)", q.Main.Sql);
        Assert.Contains("ELSE @p", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => (p.Value as string) == "Khác");
        Assert.Contains("GROUP BY 1, 2", q.Main.Sql);
    }

    [Fact]
    public void Detail_table_uses_rows_mode_with_paging_and_sort()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "o.order_id" }, new() { Field = "o.shop_name" }, new() { Field = "net_revenue" }],
            Sort = [new() { Field = "net_revenue", Dir = "desc" }],
            Limit = 50,
            Offset = 100,
        }, Ctx);

        Assert.Equal(QueryModes.Rows, q.Mode);
        Assert.Contains("ORDER BY \"d2\" DESC NULLS LAST LIMIT 50 OFFSET 100", q.Main.Sql);
        Assert.DoesNotContain("GROUP BY", q.Main.Sql);
        Assert.EndsWith("SELECT COUNT(*) FROM b", q.Count.Sql);
    }

    [Fact]
    public void Limit_is_capped_by_system_limits()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "o.order_id" }],
            Limit = 1_000_000,
        }, Ctx);
        Assert.Equal(1000, q.Limit);
        Assert.Contains("LIMIT 1000", q.Main.Sql);
    }

    [Fact]
    public void Metric_from_library_compiles_against_model_columns()
    {
        var aov = new MetricInfo { Code = "aov", Label = "Giá trị đơn TB", Expression = "RATIO(SUM(net_revenue), COUNT_DISTINCT(o.order_id))", Format = "money" };
        var q = ModelQueryCompiler.Compile(Input(null, aov), new QuerySpec { Measures = [new() { Metric = "aov" }] }, Ctx);

        Assert.Contains("((SUM(b.\"c4\"))::numeric / NULLIF(COUNT(DISTINCT b.\"c3\"), 0)) AS \"m0\"", q.Main.Sql);
        Assert.Equal("aov", q.Columns.Single().Key);
        Assert.Equal("Giá trị đơn TB", q.Columns.Single().Label);
    }

    [Fact]
    public void Between_dates_on_datetime_column_becomes_utc_half_open_range()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Filters = [new() { Field = "o.created_at", Op = "between", Value = Json(new[] { "2026-10-01", "2026-10-31" }) }],
        }, Ctx);

        Assert.Contains("(b.\"c5\" >= @p", q.Main.Sql);
        Assert.Contains("AND b.\"c5\" < @p", q.Main.Sql);
        Assert.Equal(new DateTimeOffset(2026, 9, 30, 17, 0, 0, TimeSpan.Zero),
            Param(q.Main, v => v is DateTimeOffset));
        Assert.Contains(q.Main.Parameters, p => p.Value is DateTimeOffset d && d == new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Relative_last_30_days_on_date_column()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Filters = [new() { Field = "order_day", Op = "relative", Value = Json("last_30_days") }],
        }, Ctx);

        Assert.Contains(q.Main.Parameters, p => p.Value is DateOnly d && d == new DateOnly(2026, 9, 21));
        Assert.Contains(q.Main.Parameters, p => p.Value is DateOnly d && d == new DateOnly(2026, 10, 21));
    }

    [Fact]
    public void In_filter_uses_typed_array_parameter()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Filters = [new() { Field = "o.shop_name", Op = "in", Value = Json(new[] { "Shop A", "Shop B'; DROP TABLE x; --" }) }],
        }, Ctx);

        Assert.Contains("(b.\"c1\" = ANY(@p", q.Main.Sql);
        Assert.DoesNotContain("DROP", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => p.Value is string[] arr && arr.Length == 2);
    }

    [Fact]
    public void Contains_filter_escapes_like_wildcards()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "o.order_id" }],
            Filters = [new() { Field = "o.shop_name", Op = "contains", Value = Json("50%_off") }],
        }, Ctx);

        Assert.Contains("ILIKE @p", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => (p.Value as string) == "%50\\%\\_off%");
    }

    [Fact]
    public void Previous_period_comparison_shifts_month_range()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Filters = [new() { Field = "order_day", Op = "relative", Value = Json("this_month") }],
            Comparison = new() { Type = "previous_period" },
        }, Ctx);

        Assert.NotNull(q.Comparison);
        Assert.Equal(new DateRange(new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1)), q.ComparisonRange);
        Assert.Contains(q.Comparison!.Parameters, p => p.Value is DateOnly d && d == new DateOnly(2026, 9, 1));
    }

    [Fact]
    public void Unknown_field_in_spec_is_reported()
    {
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(),
            new QuerySpec { Measures = [new() { Field = "revenue" }] }, Ctx));
        Assert.Equal(ErrorCode.DataFieldNotFound, ex.Code);
    }

    [Fact]
    public void Sum_on_text_field_is_rejected()
    {
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(),
            new QuerySpec { Measures = [new() { Field = "o.shop_name", Agg = "sum" }] }, Ctx));
        Assert.Equal(ErrorCode.InvalidQuery, ex.Code);
    }

    [Fact]
    public void Grain_on_text_field_is_rejected()
    {
        Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "o.shop_name", Grain = "month" }],
            Measures = [new() { Field = "net_revenue" }],
        }, Ctx));
    }

    [Fact]
    public void Wrong_filter_value_type_is_rejected()
    {
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Filters = [new() { Field = "net_revenue", Op = "gt", Value = Json("nhiều") }],
        }, Ctx));
        Assert.Equal(ErrorCode.InvalidFilter, ex.Code);
    }

    [Fact]
    public void Comparison_without_time_filter_is_skipped()
    {
        var q = ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Measures = [new() { Field = "net_revenue" }],
            Comparison = new(),
        }, Ctx);

        Assert.Null(q.Comparison);
        Assert.Null(q.ComparisonRange);
    }

    [Fact]
    public void Comparison_on_rows_query_is_rejected()
    {
        Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Mode = "rows",
            Dimensions = [new() { Field = "o.order_id" }],
            Comparison = new(),
        }, Ctx));
    }

    [Fact]
    public void Sort_on_column_not_in_result_is_rejected()
    {
        Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(), new QuerySpec
        {
            Dimensions = [new() { Field = "p.category" }],
            Measures = [new() { Field = "net_revenue" }],
            Sort = [new() { Field = "o.shop_name" }],
        }, Ctx));
    }

    [Fact]
    public void Unjoined_source_is_rejected()
    {
        var definition = OrdersModel() with { Joins = [] };
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(definition),
            new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx));
        Assert.Equal(ErrorCode.InvalidModelDefinition, ex.Code);
        Assert.Contains("chưa được nối", ex.Message);
    }

    [Fact]
    public void Join_on_fields_of_different_types_is_rejected()
    {
        var definition = OrdersModel() with { Joins = [new() { Alias = "p", On = [["o.amount", "p.product_id"]] }] };
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(definition),
            new QuerySpec { Measures = [new() { Field = "net_revenue" }] }, Ctx));
        Assert.Contains("Không thể nối", ex.Message);
    }

    [Fact]
    public void Calc_with_declared_type_mismatch_is_rejected()
    {
        var definition = OrdersModel() with
        {
            Steps = [new() { Type = "calc", Key = "bad", Expr = "o.shop_name", DataType = "money" }],
            Output = [new() { Key = "bad", Role = "dimension" }],
        };
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(definition),
            new QuerySpec { Dimensions = [new() { Field = "bad" }] }, Ctx));
        Assert.Contains("khai báo kiểu money", ex.Message);
    }

    [Fact]
    public void Measure_role_on_text_column_is_rejected()
    {
        var definition = OrdersModel() with { Output = [new() { Key = "o.shop_name", Role = "measure" }] };
        Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(definition),
            new QuerySpec { Dimensions = [new() { Field = "o.shop_name" }] }, Ctx));
    }

    [Fact]
    public void Invalid_metric_expression_reports_metric_code()
    {
        var bad = new MetricInfo { Code = "bad", Label = "Bad", Expression = "SUM(o.shop_name)" };
        var ex = Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(null, bad),
            new QuerySpec { Measures = [new() { Metric = "bad" }] }, Ctx));
        Assert.Equal(ErrorCode.InvalidExpression, ex.Code);
        Assert.Contains("'bad'", ex.Message);
    }
}
