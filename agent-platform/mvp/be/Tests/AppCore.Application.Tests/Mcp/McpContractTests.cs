using AppCore.Application.Features.Mcp;
using AppCore.Domain.Constants;
using System.Text.Json;

namespace AppCore.Application.Tests.Mcp;

public sealed class McpContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly Guid Model = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Build_dashboard_example_from_tool_description_deserializes()
    {
        var json = $$"""
            {
              "title": "Doanh thu tháng này so với tháng trước",
              "description": "tuỳ chọn",
              "items": [
                { "type": "kpi", "title": "Tổng doanh thu", "modelId": "{{Model}}", "width": "quarter",
                  "query": { "measures": [ { "metric": "revenue" } ],
                             "filters": [ { "field": "order_date", "op": "relative", "value": "this_month" } ],
                             "comparison": { "type": "previous_period", "timeField": "order_date" } } },
                { "type": "line", "title": "Theo ngày", "modelId": "{{Model}}",
                  "query": { "mode": "aggregate", "dimensions": [ { "field": "order_date", "grain": "day" } ],
                             "measures": [ { "field": "amount", "agg": "sum", "key": "revenue" } ],
                             "sort": [ { "field": "order_date", "dir": "asc" } ], "limit": 100 } },
                { "type": "insight", "text": "Nhận định." }
              ]
            }
            """;

        var command = JsonSerializer.Deserialize<McpBuildDashboardCommand>(json, Web)!;

        Assert.Equal("Doanh thu tháng này so với tháng trước", command.Title);
        Assert.Equal(3, command.Items.Count);

        var kpi = command.Items[0];
        Assert.Equal("kpi", kpi.Type);
        Assert.Equal(Model, kpi.ModelId);
        Assert.Equal("quarter", kpi.Width);
        Assert.Equal("revenue", kpi.Query!.Measures.Single().Metric);
        var filter = kpi.Query.Filters.Single();
        Assert.Equal("relative", filter.Op);
        Assert.Equal("this_month", filter.Value!.Value.GetString());
        Assert.Equal("previous_period", kpi.Query.Comparison!.Type);
        Assert.Equal("order_date", kpi.Query.Comparison.TimeField);

        var line = command.Items[1].Query!;
        Assert.Equal("day", line.Dimensions.Single().Grain);
        Assert.Equal("sum", line.Measures.Single().Agg);
        Assert.Equal("asc", line.Sort.Single().Dir);
        Assert.Equal(100, line.Limit);

        Assert.Null(command.Items[2].ModelId);
        Assert.Equal("Nhận định.", command.Items[2].Text);

        Assert.Empty(McpDashboardRules.ValidateSpec(command.Title, command.Items));
    }

    [Fact]
    public void Run_query_example_from_tool_description_deserializes()
    {
        var json = """
            { "measures": [ { "metric": "revenue" } ],
              "filters": [ { "field": "order_date", "op": "relative", "value": "this_month" },
                           { "field": "channel", "op": "in", "value": ["TikTok", "Shopee"] },
                           { "field": "amount", "op": "between", "value": [10, 20] } ],
              "comparison": { "type": "previous_period", "timeField": "order_date" } }
            """;

        var spec = JsonSerializer.Deserialize<AppCore.Application.Features.DataStudio.Query.QuerySpec>(json, Web)!;

        Assert.Equal(3, spec.Filters.Count);
        Assert.Equal(JsonValueKind.Array, spec.Filters[1].Value!.Value.ValueKind);
        Assert.Equal(2, spec.Filters[2].Value!.Value.GetArrayLength());
    }

    [Fact]
    public void Success_response_uses_the_keys_the_mcp_server_reads()
    {
        var ok = JsonSerializer.SerializeToElement(BaseResultOf(new McpDashboardResultDto { Slug = "ai-1", AppCode = "ai-u-x", Title = "T" }), Web);

        Assert.True(ok.GetProperty("success").GetBoolean());
        var data = ok.GetProperty("data");
        Assert.Equal("ai-1", data.GetProperty("slug").GetString());
        Assert.Equal("ai-u-x", data.GetProperty("appCode").GetString());
    }

    [Fact]
    public void Failure_response_carries_error_descriptions_under_errors()
    {
        var failure = BaseResultFail("items[1]: lỗi");
        var json = JsonSerializer.SerializeToElement(failure, Web);

        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("items[1]: lỗi", json.GetProperty("errors")[0].GetProperty("description").GetString());
    }

    private static object BaseResultOf<T>(T data) => AppCore.Application.Wrappers.BaseResult<T>.Ok(data);

    private static object BaseResultFail(string message) => AppCore.Application.Wrappers.BaseResult<McpDashboardResultDto>.Failure(
        new AppCore.Application.Wrappers.Error(AppCore.Application.Wrappers.ErrorCode.FieldDataInvalid, message));
}
