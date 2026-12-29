using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public class ContractsAndRangesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Query_spec_example_from_design_doc_round_trips()
    {
        const string json = """
            {
              "model": "orders_enriched",
              "dimensions": [ { "field": "order_day", "grain": "day" } ],
              "breakdown":  { "field": "o.shop_name", "top": 5, "othersLabel": "Khác" },
              "measures":   [ { "field": "net_revenue", "agg": "sum" }, { "metric": "aov" } ],
              "filters":    [ { "field": "p.category", "op": "in", "value": ["Mỹ phẩm"] } ],
              "sort":       [ { "field": "order_day", "dir": "asc" } ],
              "limit": 500,
              "comparison": { "type": "previous_period" }
            }
            """;

        var spec = JsonSerializer.Deserialize<QuerySpec>(json, Web)!;
        Assert.Equal("order_day", spec.Dimensions[0].Field);
        Assert.Equal(5, spec.Breakdown!.Top);
        Assert.Equal("aov", spec.Measures[1].Metric);
        Assert.Equal("Mỹ phẩm", spec.Filters[0].Value!.Value[0].GetString());
        Assert.Equal(500, spec.Limit);

        var again = JsonSerializer.Deserialize<QuerySpec>(JsonSerializer.Serialize(spec, Web), Web)!;
        Assert.Equal(JsonSerializer.Serialize(spec, Web), JsonSerializer.Serialize(again, Web));
    }

    [Fact]
    public void Model_definition_example_parses()
    {
        var datasetId = Guid.NewGuid();
        var json = $$"""
            {
              "sources": [ { "alias": "o", "datasetId": "{{datasetId}}" } ],
              "steps": [ { "type": "calc", "key": "net", "expr": "o.amount - o.discount", "dataType": "money" } ],
              "output": [ { "key": "net", "role": "measure", "defaultAgg": "sum" } ],
              "rowSecurity": { "subTenantField": "o.sub_tenant_id" }
            }
            """;

        var definition = DataModelDefinition.Parse(json);
        Assert.Equal(datasetId, definition.Sources[0].DatasetId);
        Assert.Equal("net", definition.Steps[0].Key);
        Assert.Equal("o.sub_tenant_id", definition.RowSecurity!.SubTenantField);
        Assert.Equal(definition.ToJson(), DataModelDefinition.Parse(definition.ToJson()).ToJson());
    }

    [Theory]
    [InlineData("today", "2026-10-20", "2026-10-21")]
    [InlineData("yesterday", "2026-10-19", "2026-10-20")]
    [InlineData("last_7_days", "2026-10-14", "2026-10-21")]
    [InlineData("this_week", "2026-10-19", "2026-10-26")]
    [InlineData("last_week", "2026-10-12", "2026-10-19")]
    [InlineData("wtd", "2026-10-19", "2026-10-21")]
    [InlineData("this_month", "2026-10-01", "2026-11-01")]
    [InlineData("last_month", "2026-09-01", "2026-10-01")]
    [InlineData("mtd", "2026-10-01", "2026-10-21")]
    [InlineData("this_quarter", "2026-10-01", "2027-01-01")]
    [InlineData("last_quarter", "2026-07-01", "2026-10-01")]
    [InlineData("ytd", "2026-01-01", "2026-10-21")]
    [InlineData("last_year", "2025-01-01", "2026-01-01")]
    public void Relative_ranges_on_tuesday_20_october_2026(string code, string from, string to)
    {
        var range = RelativeDateRanges.Resolve(code, new DateOnly(2026, 10, 20));
        Assert.Equal(new DateRange(DateOnly.Parse(from), DateOnly.Parse(to)), range);
    }

    [Fact]
    public void Unknown_relative_code_returns_null()
    {
        Assert.Null(RelativeDateRanges.Resolve("next_century", new DateOnly(2026, 10, 20)));
    }

    [Fact]
    public void Previous_of_whole_months_shifts_by_month_length()
    {
        var march = new DateRange(new DateOnly(2024, 3, 1), new DateOnly(2024, 4, 1));
        Assert.Equal(new DateRange(new DateOnly(2024, 2, 1), new DateOnly(2024, 3, 1)), march.Previous());

        var quarter = new DateRange(new DateOnly(2026, 10, 1), new DateOnly(2027, 1, 1));
        Assert.Equal(new DateRange(new DateOnly(2026, 7, 1), new DateOnly(2026, 10, 1)), quarter.Previous());
    }

    [Fact]
    public void Previous_of_arbitrary_range_shifts_by_days()
    {
        var week = new DateRange(new DateOnly(2026, 10, 14), new DateOnly(2026, 10, 21));
        Assert.Equal(new DateRange(new DateOnly(2026, 10, 7), new DateOnly(2026, 10, 14)), week.Previous());
    }

    [Fact]
    public void Start_of_day_in_vietnam_is_17h_utc_previous_day()
    {
        Assert.Equal(new DateTimeOffset(2026, 10, 19, 17, 0, 0, TimeSpan.Zero),
            RelativeDateRanges.StartOfDayUtc(new DateOnly(2026, 10, 20), "Asia/Ho_Chi_Minh"));
    }

    [Theory]
    [InlineData("payment", new object[] { "payment" })]
    [InlineData("$.payment.total", new object[] { "payment", "total" })]
    [InlineData("$['Tên shop'].id", new object[] { "Tên shop", "id" })]
    [InlineData("$.items[0].sku", new object[] { "items", 0, "sku" })]
    public void Json_path_parsing(string path, object[] expected)
    {
        Assert.Equal(expected, JsonPathSql.Parse(path));
    }

    [Fact]
    public void Json_path_keys_with_quotes_are_escaped()
    {
        Assert.Equal("(x.payload -> 'it''s')", JsonPathSql.Accessor("x.payload", "$['it''s']".Replace("''", "'")));
    }

    [Theory]
    [InlineData("$.")]
    [InlineData("$..a")]
    [InlineData("$[abc]")]
    [InlineData("$.a[")]
    public void Invalid_json_paths_are_rejected(string path)
    {
        Assert.Throws<QueryCompileException>(() => JsonPathSql.Parse(path));
    }
}
