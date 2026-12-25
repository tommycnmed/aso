using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Application.Features.DashboardStudio.Widgets;

public sealed record SlotFieldInfo(string Key, string DataType, string Role, string? DefaultAgg);

public sealed record SlotRange(int Min, int? Max)
{
    public bool Allows(int count) => count >= Min && (Max is null || count <= Max);

    public string Describe() => Max switch
    {
        null => $"ít nhất {Min}",
        _ when Max == Min => $"đúng {Min}",
        0 => "không dùng",
        _ when Min == 0 => $"tối đa {Max}",
        _ => $"từ {Min} đến {Max}",
    };
}

public sealed record WidgetSlotRule
{
    public SlotRange Dimensions { get; init; } = new(0, 0);
    public SlotRange Measures { get; init; } = new(0, 0);
    public SlotRange Breakdown { get; init; } = new(0, 0);

    public string Mode { get; init; } = QueryModes.Aggregate;

    public bool BreakdownNeedsSingleMeasure { get; init; }

    public bool DimensionMustBeTime { get; init; }

    public bool ModelRequired { get; init; } = true;
}

public static class WidgetSlotRules
{
    private static readonly IReadOnlySet<string> NumericAggs = new HashSet<string> { "sum", "avg" };
    private static readonly IReadOnlySet<string> AllAggs = new HashSet<string> { "sum", "avg", "min", "max", "count", "count_distinct" };
    private static readonly IReadOnlySet<string> TemporalTypes = new HashSet<string> { DataTypes.Date, DataTypes.DateTime };
    private static readonly IReadOnlySet<string> Grains = new HashSet<string> { "hour", "day", "week", "month", "quarter", "year" };

    public static readonly IReadOnlyDictionary<string, WidgetSlotRule> Rules = new Dictionary<string, WidgetSlotRule>
    {
        [WidgetTypes.Kpi] = new() { Measures = new(1, 2), Dimensions = new(0, 1), DimensionMustBeTime = true },
        [WidgetTypes.Gauge] = new() { Measures = new(1, 2) },
        [WidgetTypes.Line] = new() { Dimensions = new(1, 1), Measures = new(1, null), Breakdown = new(0, 1), BreakdownNeedsSingleMeasure = true },
        [WidgetTypes.Area] = new() { Dimensions = new(1, 1), Measures = new(1, null), Breakdown = new(0, 1), BreakdownNeedsSingleMeasure = true },
        [WidgetTypes.Bar] = new() { Dimensions = new(1, 1), Measures = new(1, null), Breakdown = new(0, 1), BreakdownNeedsSingleMeasure = true },
        [WidgetTypes.Combo] = new() { Dimensions = new(1, 1), Measures = new(2, null) },
        [WidgetTypes.Pie] = new() { Dimensions = new(1, 1), Measures = new(1, 1) },
        [WidgetTypes.Funnel] = new() { Dimensions = new(1, 1), Measures = new(1, 1) },
        [WidgetTypes.Scatter] = new() { Dimensions = new(0, 1), Measures = new(2, 3) },
        [WidgetTypes.Heatmap] = new() { Dimensions = new(2, 2), Measures = new(1, 1) },
        [WidgetTypes.Treemap] = new() { Dimensions = new(1, 2), Measures = new(1, 1) },
        [WidgetTypes.Table] = new() { Mode = QueryModes.Rows, Dimensions = new(1, null) },
        [WidgetTypes.SummaryTable] = new() { Dimensions = new(1, null), Measures = new(1, null) },
        [WidgetTypes.Pivot] = new() { Dimensions = new(1, 3), Breakdown = new(1, 1), Measures = new(1, null) },
        [WidgetTypes.List] = new() { Mode = QueryModes.Rows, Dimensions = new(1, null) },
        [WidgetTypes.Html] = new() { ModelRequired = false, Dimensions = new(0, null), Measures = new(0, null), Breakdown = new(0, 1) },
        [WidgetTypes.Text] = new() { ModelRequired = false, Measures = new(0, 1) },
    };

    public static bool RequiresModel(string widgetType)
        => Rules.TryGetValue(widgetType, out var rule) && rule.ModelRequired;

    public static List<string> Validate(string widgetType, QuerySpec? spec,
        IReadOnlyDictionary<string, SlotFieldInfo> fields, IReadOnlySet<string> metricCodes)
    {
        var issues = new List<string>();
        if (!Rules.TryGetValue(widgetType, out var rule))
        {
            issues.Add($"Loại widget '{widgetType}' không được hỗ trợ.");
            return issues;
        }
        if (spec is null)
        {
            if (rule.ModelRequired)
                issues.Add("Widget cần cấu hình dữ liệu (Query Spec).");
            return issues;
        }

        var mode = spec.Mode ?? (spec.Measures.Count > 0 ? QueryModes.Aggregate : QueryModes.Rows);
        if (rule.ModelRequired && mode != rule.Mode)
            issues.Add(rule.Mode == QueryModes.Rows
                ? "Loại widget này hiển thị dòng chi tiết (mode = rows), không dùng chỉ số tổng hợp."
                : "Loại widget này cần dữ liệu tổng hợp (mode = aggregate).");

        CheckCount(issues, "trường chiều (dimension)", spec.Dimensions.Count, rule.Dimensions);
        CheckCount(issues, "chỉ số (measure)", spec.Measures.Count, rule.Measures);
        CheckCount(issues, "trường chia series/cột (breakdown)", spec.Breakdown is null ? 0 : 1, rule.Breakdown);
        if (rule.BreakdownNeedsSingleMeasure && spec.Breakdown is not null && spec.Measures.Count > 1)
            issues.Add("Khi chia series theo một trường (breakdown) chỉ dùng được 1 chỉ số.");

        var rowsMode = mode == QueryModes.Rows;
        foreach (var dim in spec.Dimensions)
            CheckDimension(issues, dim.Field, dim.Grain, fields, rowsMode, rule.DimensionMustBeTime);
        if (spec.Breakdown is { } breakdown)
        {
            CheckDimension(issues, breakdown.Field, null, fields, rowsMode: false, mustBeTime: false);
            if (breakdown.Top is < 1 or > 50)
                issues.Add("Top N của breakdown phải từ 1 đến 50.");
        }

        if (widgetType == WidgetTypes.Pivot && spec.Breakdown is { } pivotAxis)
        {
            if (pivotAxis.Top is null)
                issues.Add("Pivot cần đặt Top N cho trục cột (tối đa 100 cột).");
            else if (spec.Measures.Count > 0 && spec.Measures.Count * pivotAxis.Top.Value > PivotTable.MaxColumns)
                issues.Add($"Pivot tối đa {PivotTable.MaxColumns} cột — giảm Top N xuống còn {Math.Max(1, PivotTable.MaxColumns / spec.Measures.Count)}.");
        }

        foreach (var measure in spec.Measures)
            CheckMeasure(issues, measure, fields, metricCodes);

        foreach (var filter in spec.Filters)
        {
            if (string.IsNullOrWhiteSpace(filter.Field) || !fields.ContainsKey(filter.Field))
                issues.Add($"Lọc cố định: trường '{filter.Field}' không có trong model.");
            if (!FilterOperators.All.Contains(filter.Op ?? ""))
                issues.Add($"Lọc cố định: toán tử '{filter.Op}' không hợp lệ.");
        }

        var resultKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dim in spec.Dimensions) resultKeys.Add(dim.Field);
        if (spec.Breakdown is not null) resultKeys.Add(spec.Breakdown.Field);
        foreach (var m in spec.Measures) resultKeys.Add(m.Key ?? m.Metric ?? m.Field ?? "");
        foreach (var sort in spec.Sort)
            if (!resultKeys.Contains(sort.Field) && !(rowsMode && fields.ContainsKey(sort.Field)))
                issues.Add($"Sắp xếp theo '{sort.Field}' không phải cột của widget.");

        return issues;
    }

    public static IEnumerable<string> UsedFields(QuerySpec spec)
        => spec.Dimensions.Select(d => d.Field)
            .Concat(spec.Breakdown is null ? [] : [spec.Breakdown.Field])
            .Concat(spec.Measures.Where(m => m.Field is not null).Select(m => m.Field!))
            .Concat(spec.Filters.Select(f => f.Field))
            .Concat(spec.Comparison?.TimeField is { } tf ? [tf] : [])
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct();

    private static void CheckCount(List<string> issues, string slot, int count, SlotRange range)
    {
        if (!range.Allows(count))
            issues.Add(range.Max == 0
                ? $"Loại widget này không dùng {slot}."
                : $"Cần {range.Describe()} {slot} (đang có {count}).");
    }

    private static void CheckDimension(List<string> issues, string field, string? grain,
        IReadOnlyDictionary<string, SlotFieldInfo> fields, bool rowsMode, bool mustBeTime)
    {
        if (string.IsNullOrWhiteSpace(field) || !fields.TryGetValue(field, out var info))
        {
            issues.Add($"Trường '{field}' không có trong bản xuất bản của model.");
            return;
        }
        var isTemporal = TemporalTypes.Contains(info.DataType);
        if (!rowsMode && info.Role == FieldRoles.Measure)
            issues.Add($"Trường '{field}' là chỉ số, không dùng làm chiều nhóm được.");
        if (mustBeTime && !isTemporal && info.Role != FieldRoles.Time)
            issues.Add($"Trường '{field}' phải là trường thời gian.");
        if (grain is not null)
        {
            if (!Grains.Contains(grain))
                issues.Add($"Độ chi tiết thời gian '{grain}' không hợp lệ.");
            else if (!isTemporal)
                issues.Add($"Chỉ trường ngày/giờ mới chọn được độ chi tiết thời gian ('{field}').");
        }
    }

    private static void CheckMeasure(List<string> issues, QueryMeasure measure,
        IReadOnlyDictionary<string, SlotFieldInfo> fields, IReadOnlySet<string> metricCodes)
    {
        if (!string.IsNullOrWhiteSpace(measure.Metric))
        {
            if (!metricCodes.Contains(measure.Metric))
                issues.Add($"Chỉ số '{measure.Metric}' không có trong thư viện chỉ số của model.");
            return;
        }
        if (string.IsNullOrWhiteSpace(measure.Field) || !fields.TryGetValue(measure.Field, out var info))
        {
            issues.Add($"Chỉ số dùng trường '{measure.Field}' không có trong model.");
            return;
        }
        var agg = measure.Agg ?? info.DefaultAgg ?? (DataTypes.Numeric.Contains(info.DataType) ? "sum" : "count");
        if (!AllAggs.Contains(agg))
            issues.Add($"Hàm tổng hợp '{agg}' không hợp lệ.");
        else if (NumericAggs.Contains(agg) && !DataTypes.Numeric.Contains(info.DataType))
            issues.Add($"Không tính {agg} được cho trường '{measure.Field}' kiểu {info.DataType} — dùng count/count_distinct.");
    }
}
