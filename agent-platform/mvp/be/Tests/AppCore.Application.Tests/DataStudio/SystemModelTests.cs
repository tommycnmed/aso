using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Wrappers;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public class SystemModelTests
{
    private static readonly QueryExecutionContext Ctx = new()
    {
        TenantId = "tenant-1",
        Today = new DateOnly(2026, 10, 20),
    };

    private static ModelCompileInput Input(SystemModelDefinition system)
        => new()
        {
            Definition = system.Definition,
            Metrics = system.Metrics
                .Select(m => new MetricInfo { Code = m.Code, Label = m.Label, Expression = m.Expression, Format = m.Format })
                .ToList(),
        };

    private static ModelCompileInput CustomInput(DataModelDefinition definition, params MetricInfo[] metrics)
        => new() { Definition = definition, Metrics = metrics };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    private static QueryCompileException Invalid(DataModelDefinition definition)
    {
        try
        {
            ModelBaseBuilder.Build(CustomInput(definition), Ctx, new SqlParameterBag());
            throw new Xunit.Sdk.XunitException("Đáng lẽ phải báo lỗi.");
        }
        catch (QueryCompileException ex)
        {
            return ex;
        }
    }

    [Fact]
    public void Every_system_model_compiles_and_only_reads_whitelisted_tables()
    {
        var system = SystemModelCatalog.All;
        Assert.Equal(4, system.Count);

        foreach (var model in system)
        {
            var meta = ModelBaseBuilder.Build(Input(model), Ctx, new SqlParameterBag());
            Assert.NotEmpty(meta.Ordered);
            Assert.DoesNotContain("raw_ingest_records", meta.Sql);
            Assert.DoesNotContain("dataset_id", meta.Sql);
            Assert.Contains(".tenant_id", meta.Sql);
            Assert.Contains(".is_deleted = false", meta.Sql);
        }
    }

    [Fact]
    public void Metric_snapshot_model_joins_sub_tenants_and_keeps_tenant_filter()
    {
        var model = SystemModelCatalog.All.Single(m => m.Code == SystemModelCatalog.MetricSnapshotsCode);
        var bag = new SqlParameterBag();
        var meta = ModelBaseBuilder.Build(Input(model), Ctx, bag);

        Assert.Contains("FROM \"dashboard_metric_snapshots\" AS \"s_m\"", meta.Sql);
        Assert.Contains("LEFT JOIN \"sub_tenants\" AS \"s_st\" ON \"s_st\".tenant_id = @p0", meta.Sql);
        Assert.Contains("\"s_m\".tenant_id = @p0", meta.Sql);
        Assert.Contains("\"s_m\".is_deleted = false", meta.Sql);
        Assert.Contains("\"s_st\".is_deleted = false", meta.Sql);
        Assert.Contains("\"s_m\".sub_tenant_id = \"s_st\".id", meta.Sql);
        Assert.Equal(Ctx.TenantId, bag.Items.First(p => p.Key == "@p0").Value);
    }
    [Fact]
    public void Kpi_query_uses_metric_relative_range_and_previous_period()
    {
        var model = SystemModelCatalog.All.Single(m => m.Code == SystemModelCatalog.MetricSnapshotsCode);
        var spec = new QuerySpec
        {
            Measures = [new() { Metric = "roas" }],
            Filters = [new() { Field = "m.period_start", Op = "relative", Value = Json("last_30_days") }],
            Comparison = new() { Type = "previous_period", TimeField = "m.period_start" },
        };

        var q = ModelQueryCompiler.Compile(Input(model), spec, Ctx);

        Assert.Equal("roas", q.Columns.Single(c => c.Role == "measure").Key);
        Assert.Contains(" / NULLIF(SUM(", q.Main.Sql);
        Assert.NotNull(q.Comparison);
        Assert.NotNull(q.ComparisonRange);
        Assert.DoesNotContain("2026-09", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => p.Value is DateOnly d && d == new DateOnly(2026, 9, 21));
    }

    [Fact]
    public void Products_by_category_groups_on_real_columns()
    {
        var model = SystemModelCatalog.All.Single(m => m.Code == SystemModelCatalog.ProductsCode);
        var q = ModelQueryCompiler.Compile(Input(model), new QuerySpec
        {
            Dimensions = [new() { Field = "p.category" }],
            Measures = [new() { Field = "p.gmv" }],
            Sort = [new() { Field = "p.gmv", Dir = "desc" }],
            Limit = 5,
        }, Ctx);

        Assert.Contains("GROUP BY", q.Main.Sql);
        Assert.Contains("\"s_p\".category", q.Main.Sql);
        Assert.Contains("\"s_p\".gmv", q.Main.Sql);
        Assert.DoesNotContain("payload", q.Main.Sql);
    }

    [Fact]
    public void Row_security_filters_sub_tenant_for_table_sources()
    {
        var model = SystemModelCatalog.All.Single(m => m.Code == SystemModelCatalog.CampaignsCode);
        var scoped = Ctx with { SubTenantId = "00000000-0000-0000-0001-000000000001" };
        var q = ModelQueryCompiler.Compile(Input(model), new QuerySpec
        {
            Mode = "rows",
            Dimensions = [new() { Field = "c.name" }],
        }, scoped);

        Assert.Contains("\"s_c\".sub_tenant_id)::text = @p", q.Main.Sql);
        Assert.Contains(q.Main.Parameters, p => p.Value is "00000000-0000-0000-0001-000000000001");
    }

    [Fact]
    public void Table_outside_whitelist_is_rejected()
    {
        var definition = new DataModelDefinition
        {
            Sources = [new() { Alias = "u", Kind = "table", Table = "users", Columns = [new() { Key = "id" }] }],
            Output = [new() { Key = "u.id", Role = "id" }],
        };

        var error = Invalid(definition);
        Assert.Contains("danh sách bảng hệ thống", error.Message);
    }

    [Fact]
    public void Column_outside_whitelist_is_rejected()
    {
        var definition = new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "p",
                    Kind = "table",
                    Table = SystemTableCatalog.Products,
                    Columns = [new() { Key = "password" }],
                },
            ],
            Output = [new() { Key = "p.password", Role = "attribute" }],
        };

        var error = Invalid(definition);
        Assert.Contains("không thuộc bảng hệ thống", error.Message);
    }

    [Fact]
    public void Column_type_must_match_real_column()
    {
        var definition = new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "p",
                    Kind = "table",
                    Table = SystemTableCatalog.Products,
                    Columns = [new() { Key = "gmv", DataType = "text" }],
                },
            ],
            Output = [new() { Key = "p.gmv", Role = "dimension" }],
        };

        var error = Invalid(definition);
        Assert.Contains("không khớp kiểu thật", error.Message);
    }

    [Fact]
    public void Table_source_does_not_need_dataset_metadata()
    {
        var definition = new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "p",
                    Kind = "table",
                    Table = SystemTableCatalog.Products,
                    Columns = [new() { Key = "name" }],
                },
            ],
            Output = [new() { Key = "p.name", Role = "dimension" }],
        };

        var input = new ModelCompileInput { Definition = definition, DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>() };
        var meta = ModelBaseBuilder.Build(input, Ctx, new SqlParameterBag());
        Assert.Contains("\"s_p\".name", meta.Sql);
    }
}
