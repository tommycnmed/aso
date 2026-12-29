using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class WidgetSlotRulesTests
{
    private static readonly Dictionary<string, SlotFieldInfo> Fields = new[]
    {
        new SlotFieldInfo("ngay", "date", "time", null),
        new SlotFieldInfo("thoi_diem", "datetime", "time", null),
        new SlotFieldInfo("kenh", "text", "dimension", null),
        new SlotFieldInfo("nhan_su", "text", "dimension", null),
        new SlotFieldInfo("ma", "text", "id", null),
        new SlotFieldInfo("doanh_so", "money", "measure", "sum"),
        new SlotFieldInfo("so_luong", "integer", "measure", "sum"),
        new SlotFieldInfo("ty_le", "percent", "measure", "avg"),
    }.ToDictionary(f => f.Key);

    private static readonly HashSet<string> Metrics = ["aov"];

    private static QueryDimension D(string field, string? grain = null) => new() { Field = field, Grain = grain };
    private static QueryMeasure M(string field, string? agg = null) => new() { Field = field, Agg = agg };
    private static QueryMeasure Metric(string code) => new() { Metric = code };

    private static QuerySpec Agg(QueryDimension[]? dims = null, QueryMeasure[]? measures = null, QueryBreakdown? breakdown = null) => new()
    {
        Dimensions = [.. dims ?? []],
        Measures = [.. measures ?? []],
        Breakdown = breakdown,
    };

    private static QuerySpec Rows(params string[] columns) => new() { Mode = "rows", Dimensions = columns.Select(c => D(c)).ToList() };

    public static TheoryData<string, QuerySpec?> ValidCases() => new()
    {
        { WidgetTypes.Kpi, Agg(measures: [M("doanh_so")]) },
        { WidgetTypes.Kpi, Agg(measures: [M("kenh")]) },
        { WidgetTypes.Kpi, Agg(dims: [D("ngay", "day")], measures: [M("doanh_so"), Metric("aov")]) },
        { WidgetTypes.Gauge, Agg(measures: [M("doanh_so"), M("so_luong")]) },
        { WidgetTypes.Line, Agg(dims: [D("ngay", "month")], measures: [M("doanh_so"), M("so_luong")]) },
        { WidgetTypes.Line, Agg(dims: [D("ngay", "day")], measures: [M("doanh_so")], breakdown: new() { Field = "kenh", Top = 5 }) },
        { WidgetTypes.Area, Agg(dims: [D("kenh")], measures: [Metric("aov")]) },
        { WidgetTypes.Bar, Agg(dims: [D("nhan_su")], measures: [M("doanh_so")], breakdown: new() { Field = "kenh" }) },
        { WidgetTypes.Combo, Agg(dims: [D("ngay", "week")], measures: [M("doanh_so"), M("ty_le")]) },
        { WidgetTypes.Pie, Agg(dims: [D("kenh")], measures: [M("ma", "count_distinct")]) },
        { WidgetTypes.Funnel, Agg(dims: [D("kenh")], measures: [M("so_luong")]) },
        { WidgetTypes.Scatter, Agg(dims: [D("nhan_su")], measures: [M("doanh_so"), M("so_luong"), M("ty_le")]) },
        { WidgetTypes.Heatmap, Agg(dims: [D("kenh"), D("nhan_su")], measures: [M("doanh_so")]) },
        { WidgetTypes.Treemap, Agg(dims: [D("kenh"), D("nhan_su")], measures: [M("doanh_so")]) },
        { WidgetTypes.Table, Rows("ma", "ngay", "kenh", "doanh_so") },
        { WidgetTypes.SummaryTable, Agg(dims: [D("kenh")], measures: [M("doanh_so"), M("ma", "count")]) },
        { WidgetTypes.Pivot, Agg(dims: [D("nhan_su")], measures: [M("doanh_so")], breakdown: new() { Field = "kenh", Top = 10 }) },
        { WidgetTypes.List, Rows("ma", "nhan_su") },
        { WidgetTypes.Html, null },
        { WidgetTypes.Html, Agg(dims: [D("kenh")], measures: [M("doanh_so")]) },
        { WidgetTypes.Text, Agg(measures: [M("doanh_so")]) },
    };

    public static TheoryData<string, QuerySpec?, string> InvalidCases() => new()
    {
        { WidgetTypes.Kpi, Agg(), "từ 1 đến 2 chỉ số" },
        { WidgetTypes.Kpi, Agg(dims: [D("kenh")], measures: [M("doanh_so")]), "thời gian" },
        { WidgetTypes.Gauge, Agg(dims: [D("kenh")], measures: [M("doanh_so")]), "không dùng trường chiều" },
        { WidgetTypes.Line, Agg(measures: [M("doanh_so")]), "dimension" },
        { WidgetTypes.Line, Agg(dims: [D("ngay")], measures: [M("doanh_so"), M("so_luong")], breakdown: new() { Field = "kenh" }), "breakdown" },
        { WidgetTypes.Bar, Agg(dims: [D("kenh"), D("nhan_su")], measures: [M("doanh_so")]), "đúng 1 trường chiều" },
        { WidgetTypes.Combo, Agg(dims: [D("ngay")], measures: [M("doanh_so")]), "ít nhất 2" },
        { WidgetTypes.Pie, Agg(dims: [D("kenh")], measures: [M("doanh_so"), M("so_luong")]), "đúng 1 chỉ số" },
        { WidgetTypes.Pie, Agg(dims: [D("kenh")], measures: [M("doanh_so")], breakdown: new() { Field = "nhan_su" }), "không dùng trường chia" },
        { WidgetTypes.Funnel, Agg(dims: [D("doanh_so")], measures: [M("so_luong")]), "là chỉ số" },
        { WidgetTypes.Scatter, Agg(measures: [M("doanh_so")]), "từ 2 đến 3" },
        { WidgetTypes.Heatmap, Agg(dims: [D("kenh")], measures: [M("doanh_so")]), "đúng 2" },
        { WidgetTypes.Treemap, Agg(dims: [D("kenh")], measures: []), "đúng 1 chỉ số" },
        { WidgetTypes.Table, Agg(dims: [D("kenh")], measures: [M("doanh_so")]), "mode = rows" },
        { WidgetTypes.Table, Rows(), "ít nhất 1" },
        { WidgetTypes.SummaryTable, Agg(dims: [D("kenh")]), "ít nhất 1 chỉ số" },
        { WidgetTypes.Pivot, Agg(dims: [D("nhan_su")], measures: [M("doanh_so")]), "breakdown" },
        { WidgetTypes.Pivot, Agg(dims: [D("nhan_su")], measures: [M("doanh_so")], breakdown: new() { Field = "kenh" }), "Top N" },
        { WidgetTypes.Pivot, Agg(dims: [D("nhan_su")], measures: [M("doanh_so"), M("so_luong"), M("ty_le"), M("ma", "count"), M("kenh", "count"), M("nhan_su", "count")], breakdown: new() { Field = "kenh", Top = 20 }), "100 cột" },
        { WidgetTypes.List, Rows("khong_co"), "không có trong bản xuất bản" },
        { WidgetTypes.Text, Agg(measures: [M("doanh_so"), M("so_luong")]), "tối đa 1" },
        { WidgetTypes.Kpi, Agg(measures: [M("kenh", "sum")]), "count_distinct" },
        { WidgetTypes.Kpi, Agg(measures: [M("kenh", "avg")]), "count_distinct" },
        { WidgetTypes.Kpi, Agg(measures: [M("doanh_so", "median")]), "không hợp lệ" },
        { WidgetTypes.Kpi, Agg(measures: [Metric("khong_co")]), "thư viện chỉ số" },
        { WidgetTypes.Line, Agg(dims: [D("kenh", "day")], measures: [M("doanh_so")]), "ngày/giờ" },
        { WidgetTypes.Line, Agg(dims: [D("ngay", "decade")], measures: [M("doanh_so")]), "độ chi tiết" },
        { WidgetTypes.Bar, Agg(dims: [D("kenh")], measures: [M("doanh_so")], breakdown: new() { Field = "nhan_su", Top = 80 }), "Top N" },
        { WidgetTypes.Kpi, Agg(measures: [M("doanh_so")]) with { Filters = [new() { Field = "x", Op = "eq" }] }, "Lọc cố định" },
        { WidgetTypes.Kpi, Agg(measures: [M("doanh_so")]) with { Filters = [new() { Field = "kenh", Op = "like" }] }, "toán tử" },
        { WidgetTypes.Bar, Agg(dims: [D("kenh")], measures: [M("doanh_so")]) with { Sort = [new() { Field = "nhan_su" }] }, "Sắp xếp" },
        { "radar", Agg(measures: [M("doanh_so")]), "không được hỗ trợ" },
        { WidgetTypes.Bar, null, "Query Spec" },
    };

    [Theory]
    [MemberData(nameof(ValidCases))]
    public void Valid_configurations_pass(string type, QuerySpec? spec)
        => Assert.Empty(WidgetSlotRules.Validate(type, spec, Fields, Metrics));

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Invalid_configurations_are_rejected(string type, QuerySpec? spec, string expected)
    {
        var issues = WidgetSlotRules.Validate(type, spec, Fields, Metrics);
        Assert.NotEmpty(issues);
        Assert.Contains(issues, i => i.Contains(expected, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Every_widget_type_has_a_rule()
    {
        foreach (var type in WidgetTypes.All)
            Assert.True(WidgetSlotRules.Rules.ContainsKey(type), type);
    }

    [Fact]
    public void Rows_mode_allows_sorting_by_any_model_field()
    {
        var spec = Rows("ma") with { Sort = [new() { Field = "doanh_so", Dir = "desc" }] };
        Assert.Empty(WidgetSlotRules.Validate(WidgetTypes.Table, spec, Fields, Metrics));
    }

    [Fact]
    public void Used_fields_cover_every_slot()
    {
        var spec = new QuerySpec
        {
            Dimensions = [D("ngay")],
            Breakdown = new() { Field = "kenh" },
            Measures = [M("doanh_so"), Metric("aov")],
            Filters = [new() { Field = "nhan_su", Op = "eq", Value = JsonSerializer.SerializeToElement("A") }],
            Comparison = new() { TimeField = "thoi_diem" },
        };
        Assert.Equal(["ngay", "kenh", "doanh_so", "nhan_su", "thoi_diem"], WidgetSlotRules.UsedFields(spec));
    }
}
