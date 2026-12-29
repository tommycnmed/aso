using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class AiCommentaryTests
{
    private static readonly Dictionary<string, SlotFieldInfo> Fields = new[]
    {
        new SlotFieldInfo("order_day", "date", "time", null),
        new SlotFieldInfo("o.created_at", "datetime", "time", null),
        new SlotFieldInfo("o.shop_name", "text", "dimension", null),
        new SlotFieldInfo("net_revenue", "money", "measure", "sum"),
    }.ToDictionary(f => f.Key);

    private static readonly Guid OrdersId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static AiCommentaryConfig Config(string frequency = "daily", int? history = null, string? timeField = null) => new()
    {
        Enabled = true,
        Frequency = frequency,
        HistoryPeriods = history,
        TimeField = timeField,
    };

    private static QuerySpec BarByShop() => new()
    {
        Dimensions = [new() { Field = "o.shop_name" }],
        Measures = [new() { Field = "net_revenue" }],
        Filters = [new() { Field = "order_day", Op = "relative", Value = JsonSerializer.SerializeToElement("last_30_days") }],
    };

    [Fact]
    public void Config_is_read_from_interactions_json()
    {
        var config = AiCommentaryConfig.FromInteractions("""
            {"aiChat": true, "aiCommentary": {"enabled": true, "frequency": "monthly", "historyPeriods": 6, "departments": ["MKT"], "instruction": "x"}}
            """);
        Assert.NotNull(config);
        Assert.True(config!.Enabled);
        Assert.Equal("monthly", config.Frequency);
        Assert.Equal(6, config.EffectiveHistoryPeriods);
        Assert.Equal(["MKT"], config.Departments!);
        Assert.Null(AiCommentaryConfig.FromInteractions("""{"aiChat": true}"""));
        Assert.Null(AiCommentaryConfig.FromInteractions("not json"));
    }

    [Theory]
    [InlineData("daily", 30)]
    [InlineData("monthly", 12)]
    [InlineData("quarterly", 8)]
    [InlineData("yearly", 5)]
    public void Default_history_periods_follow_frequency(string frequency, int expected)
        => Assert.Equal(expected, Config(frequency).EffectiveHistoryPeriods);

    [Fact]
    public void Time_field_is_inferred_from_filter_then_dimension_then_role()
    {
        Assert.Equal("order_day", AiCommentaryRules.ResolveTimeField(Config(), BarByShop(), Fields));
        var lineByMonth = new QuerySpec { Dimensions = [new() { Field = "o.created_at", Grain = "month" }], Measures = [new() { Field = "net_revenue" }] };
        Assert.Equal("o.created_at", AiCommentaryRules.ResolveTimeField(Config(), lineByMonth, Fields));
        var kpi = new QuerySpec { Measures = [new() { Field = "net_revenue" }] };
        Assert.Equal("order_day", AiCommentaryRules.ResolveTimeField(Config(), kpi, Fields));
        Assert.Equal("o.created_at", AiCommentaryRules.ResolveTimeField(Config(timeField: "o.created_at"), kpi, Fields));
        Assert.Null(AiCommentaryRules.ResolveTimeField(Config(timeField: "o.shop_name"), kpi, Fields));
    }

    [Fact]
    public void Validate_rejects_invalid_configs()
    {
        var model = Guid.NewGuid();
        Assert.Null(AiCommentaryRules.Validate(Config(), WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Null(AiCommentaryRules.Validate(Config() with { Enabled = false }, WidgetTypes.Html, null, null, Fields));
        Assert.Contains("không có dữ liệu", AiCommentaryRules.Validate(Config(), WidgetTypes.Html, null, null, Fields));
        Assert.Contains("Tần suất", AiCommentaryRules.Validate(Config("weekly"), WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Contains("trường thời gian",
            AiCommentaryRules.Validate(Config(), WidgetTypes.Bar, model, BarByShop(), Fields.Where(f => f.Value.DataType == "text" || f.Value.Role == "measure").ToDictionary()));
        Assert.Contains("từ 7 đến 90", AiCommentaryRules.Validate(Config(history: 5), WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Contains("từ 3 đến 36", AiCommentaryRules.Validate(Config("monthly", 40), WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Contains("Phòng ban", AiCommentaryRules.Validate(Config() with { Departments = ["KHONG_CO"] }, WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Contains("500 ký tự", AiCommentaryRules.Validate(Config() with { Instruction = new string('a', 501) }, WidgetTypes.Bar, model, BarByShop(), Fields));
        Assert.Contains("Top nhóm", AiCommentaryRules.Validate(Config() with { BreakdownTop = 11 }, WidgetTypes.Bar, model, BarByShop(), Fields));
    }

    [Theory]
    [InlineData("daily", "2026-10-28", true)]
    [InlineData("monthly", "2026-10-01", true)]
    [InlineData("monthly", "2026-10-02", false)]
    [InlineData("quarterly", "2026-10-01", true)]
    [InlineData("quarterly", "2026-11-01", false)]
    [InlineData("quarterly", "2026-01-01", true)]
    [InlineData("yearly", "2027-01-01", true)]
    [InlineData("yearly", "2026-10-01", false)]
    public void Due_dates_follow_frequency(string frequency, string today, bool due)
        => Assert.Equal(due, AiCommentaryPeriods.IsDue(frequency, DateOnly.Parse(today)));

    [Theory]
    [InlineData("daily", "2026-10-28", "2026-10-27", "2026-10-27", "2026-10-27")]
    [InlineData("daily", "2026-03-01", "2026-02-28", "2026-02-28", "2026-02-28")]
    [InlineData("monthly", "2026-10-01", "2026-09", "2026-09-01", "2026-09-30")]
    [InlineData("monthly", "2024-03-01", "2024-02", "2024-02-01", "2024-02-29")]
    [InlineData("monthly", "2027-01-01", "2026-12", "2026-12-01", "2026-12-31")]
    [InlineData("quarterly", "2026-10-01", "2026-Q3", "2026-07-01", "2026-09-30")]
    [InlineData("quarterly", "2027-01-01", "2026-Q4", "2026-10-01", "2026-12-31")]
    [InlineData("yearly", "2027-01-01", "2026", "2026-01-01", "2026-12-31")]
    public void Latest_completed_period(string frequency, string today, string key, string from, string to)
    {
        var period = AiCommentaryPeriods.LatestCompleted(frequency, DateOnly.Parse(today), 3);
        Assert.Equal(key, period.Key);
        Assert.Equal(DateOnly.Parse(from), period.From);
        Assert.Equal(DateOnly.Parse(to), period.To);

        var roundTrip = AiCommentaryPeriods.FromKey(frequency, key, 3);
        Assert.Equal(period, roundTrip);
    }

    [Fact]
    public void History_range_and_labels()
    {
        var daily = AiCommentaryPeriods.LatestCompleted("daily", new DateOnly(2026, 10, 28), 30);
        Assert.Equal(new DateOnly(2026, 9, 27), daily.HistoryFrom);
        Assert.Equal("day", daily.Grain);
        Assert.Equal("Thứ Ba 27/10/2026", daily.Label);

        var monthly = AiCommentaryPeriods.LatestCompleted("monthly", new DateOnly(2026, 10, 1), 12);
        Assert.Equal(new DateOnly(2025, 9, 1), monthly.HistoryFrom);
        Assert.Equal("Tháng 09/2026", monthly.Label);

        Assert.Equal("Quý 3/2026", AiCommentaryPeriods.LatestCompleted("quarterly", new DateOnly(2026, 10, 1), 8).Label);
        Assert.Equal("Năm 2026", AiCommentaryPeriods.LatestCompleted("yearly", new DateOnly(2027, 1, 1), 5).Label);
    }

    [Fact]
    public void Daily_tasks_expire_after_due_day_longer_periods_get_three_days()
    {
        Assert.Equal(new DateOnly(2026, 10, 28), AiCommentaryPeriods.LastRunDate("daily", new DateOnly(2026, 10, 27)));
        Assert.Equal(new DateOnly(2026, 10, 3), AiCommentaryPeriods.LastRunDate("monthly", new DateOnly(2026, 9, 30)));
    }

    [Fact]
    public void Current_query_replaces_time_filter_with_period()
    {
        var period = AiCommentaryPeriods.LatestCompleted("daily", new DateOnly(2026, 10, 28), 30);
        var spec = AiCommentaryQueryBuilder.Current(BarByShop() with { Limit = 200, Offset = 40 }, "order_day", period);

        var filter = Assert.Single(spec.Filters);
        Assert.Equal("between", filter.Op);
        Assert.Equal("""["2026-10-27","2026-10-27"]""", filter.Value!.Value.GetRawText());
        Assert.Equal(60, spec.Limit);
        Assert.Null(spec.Offset);
        Assert.Equal("o.shop_name", Assert.Single(spec.Dimensions).Field);
    }

    [Fact]
    public void History_query_groups_by_grain_and_keeps_top_groups()
    {
        var period = AiCommentaryPeriods.LatestCompleted("monthly", new DateOnly(2026, 10, 1), 12);
        var spec = AiCommentaryQueryBuilder.History(BarByShop(), "order_day", period, breakdownTop: 5);

        var dimension = Assert.Single(spec.Dimensions);
        Assert.Equal(("order_day", "month"), (dimension.Field, dimension.Grain));
        Assert.Equal("o.shop_name", spec.Breakdown!.Field);
        Assert.Equal(5, spec.Breakdown.Top);
        Assert.Equal("""["2025-09-01","2026-09-30"]""", Assert.Single(spec.Filters).Value!.Value.GetRawText());
        Assert.Equal(13 * 6, spec.Limit);
        Assert.Equal("asc", Assert.Single(spec.Sort).Dir);
    }

    [Fact]
    public void History_query_counts_rows_for_detail_tables_and_caps_rows()
    {
        var period = AiCommentaryPeriods.LatestCompleted("daily", new DateOnly(2026, 10, 28), 90);
        var table = new QuerySpec { Mode = "rows", Dimensions = [new() { Field = "o.shop_name" }, new() { Field = "order_day" }] };
        var spec = AiCommentaryQueryBuilder.History(table, "order_day", period, breakdownTop: 10);

        var measure = Assert.Single(spec.Measures);
        Assert.Equal(("count", AiCommentaryQueryBuilder.RowCountKey), (measure.Agg, measure.Key));
        Assert.Equal(AiCommentaryQueryBuilder.MaxHistoryRows, spec.Limit);
        Assert.Equal("aggregate", spec.Mode);
    }

    [Fact]
    public void Built_queries_compile_on_a_model()
    {
        var input = new ModelCompileInput
        {
            Definition = new DataModelDefinition
            {
                Sources = [new() { Alias = "o", DatasetId = OrdersId }],
                Steps = [new() { Type = "calc", Key = "order_day", Expr = "DATE(o.created_at)", DataType = "date" },
                    new() { Type = "calc", Key = "net_revenue", Expr = "o.amount", DataType = "money" }],
                Output =
                [
                    new() { Key = "order_day", Role = "time" },
                    new() { Key = "o.shop_name", Role = "dimension" },
                    new() { Key = "net_revenue", Role = "measure", DefaultAgg = "sum" },
                ],
            },
            DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>
            {
                [OrdersId] =
                [
                    new() { Key = "amount", JsonPath = "amount", Label = "Tiền", DataType = "money" },
                    new() { Key = "shop_name", JsonPath = "shop", Label = "Shop", DataType = "text" },
                    new() { Key = "created_at", JsonPath = "created_at", Label = "Tạo lúc", DataType = "datetime" },
                ],
            },
            ModelVersion = 1,
        };
        var ctx = new QueryExecutionContext { TenantId = "t1", Today = new DateOnly(2026, 10, 28), DepartmentCodes = ["MKT"] };
        var period = AiCommentaryPeriods.LatestCompleted("daily", ctx.Today, 30);

        var current = ModelQueryCompiler.Compile(input, AiCommentaryQueryBuilder.Current(BarByShop(), "order_day", period), ctx);
        var history = ModelQueryCompiler.Compile(input, AiCommentaryQueryBuilder.History(BarByShop(), "order_day", period, 5), ctx);

        Assert.Contains("GROUP BY", current.Main.Sql);
        Assert.Contains("date_trunc", history.Main.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(history.Main.Parameters, p => p.Value is DateOnly d && d == new DateOnly(2026, 9, 27));
    }

    private const string ValidOutput = """
        {"headline": "Doanh thu giảm 12%", "highlights": ["Shop A dẫn đầu"], "risks": [],
         "improvements": [
           {"title": "Tăng Live tối", "reason": "41% doanh thu", "action": "Live 5 tối/tuần", "priority": "high"},
           {"title": "Đẩy Video", "reason": "giảm 3 ngày", "action": "Thêm 2 video/ngày", "priority": "urgent"}
         ],
         "followUp": "", "trend": "sideways"}
        """;

    [Fact]
    public void Parse_accepts_json_wrapped_in_markdown_and_normalizes_values()
    {
        var (content, problem) = AiCommentaryPrompt.Parse($"```json\n{ValidOutput}\n```");
        Assert.Null(problem);
        Assert.Equal("Doanh thu giảm 12%", content!.Headline);
        Assert.Equal(2, content.Improvements.Count);
        Assert.Equal("medium", content.Improvements[1].Priority);
        Assert.Null(content.Trend);
        Assert.Null(content.FollowUp);
        Assert.Contains("**Gợi ý cải thiện**", AiCommentaryPrompt.ToMarkdown(content));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Xin chào")]
    [InlineData("""{"headline": "x", "improvements": [{"title": "a", "action": "b"}]}""")]
    [InlineData("""{"headline": "", "improvements": []}""")]
    public void Parse_rejects_missing_json_or_too_few_improvements(string raw)
    {
        var (content, problem) = AiCommentaryPrompt.Parse(raw);
        Assert.Null(content);
        Assert.False(string.IsNullOrEmpty(problem));
    }

    [Fact]
    public void Current_data_marks_empty_periods_and_dedupes_labels()
    {
        var result = new TabularResult
        {
            Columns = [new() { Key = "a", Label = "Shop", Type = "text", Role = "dimension" },
                new() { Key = "b", Label = "Shop", Type = "text", Role = "dimension" },
                new() { Key = "c", Label = "Doanh thu", Type = "money", Role = "measure" }],
            Rows = [["A", "B", 0m], ["C", "D", null]],
        };
        Assert.True(AiCommentaryPrompt.IsEmpty(result));
        Assert.False(AiCommentaryPrompt.IsEmpty(result with { Rows = [["A", "B", 5m]] }));

        var json = JsonSerializer.Serialize(AiCommentaryPrompt.CurrentData(result), AiCommentaryPrompt.Json);
        Assert.Contains("\"Shop (2)\":\"B\"", json);
    }
}
