using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AppCore.Application.Features.DashboardStudio.Sales;

public sealed record SalesDatasetSpec(
    string Key,
    string? Code,
    string? LarkTableId,
    string NameSuffix,
    IReadOnlyList<DatasetFieldDto> Fields);

public sealed record SalesSourceRef(string Alias, string Dataset);

public sealed record SalesModelSpec(
    string Code,
    string Name,
    string Description,
    IReadOnlyList<SalesSourceRef> Sources,
    IReadOnlyList<ModelJoin> Joins,
    IReadOnlyList<ModelStep> Steps,
    IReadOnlyList<ModelOutputField> Output)
{
    public IReadOnlySet<string> Keys { get; } = Output.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);

    public DataModelDefinition Build(IReadOnlyDictionary<string, Guid> datasetIds) => new()
    {
        Sources = Sources.Select(s => new ModelSource { Alias = s.Alias, DatasetId = datasetIds[s.Dataset] }).ToList(),
        Joins = Joins.ToList(),
        Steps = Steps.ToList(),
        Output = Output.ToList(),
    };
}

public sealed record SalesWidgetSpec(string Code, string Name, string WidgetType, string ModelCode, QuerySpec Query, object? Visual);

public sealed record SalesItemSpec
{
    public string? Ref { get; init; }
    public string? Widget { get; init; }
    public string? Element { get; init; }
    public object? Config { get; init; }
    public string? Parent { get; init; }
    public string? Tab { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public int W { get; init; }
    public int H { get; init; }
}

public sealed record SalesFilterSpec(string Key, string Label, string Type, string? OptionsModel, string? OptionsField, string[] Fields);

public sealed record SalesPageSpec(
    string Code,
    string Name,
    string Icon,
    IReadOnlyList<SalesFilterSpec> Filters,
    IReadOnlyList<SalesItemSpec> Items);

public sealed record SalesMenuSpec(string Title, string Icon, string? Page, IReadOnlyList<SalesMenuSpec> Children)
{
    public static SalesMenuSpec Item(string title, string icon, string page) => new(title, icon, page, []);

    public static SalesMenuSpec Group(string title, string icon, params SalesMenuSpec[] children) => new(title, icon, null, children);
}

internal static class SalesSpecBuilders
{
    public static string Lark(string column) => $"$['{column}']";

    public static DatasetFieldDto Field(string key, string path, string label, string dataType,
        string? display = null, string? dateFormat = null, bool pii = false) => new()
        {
            Key = key,
            JsonPath = path,
            Label = label,
            DataType = dataType,
            DisplayType = display,
            DateFormat = dateFormat,
            IsPii = pii,
        };

    public static DatasetFieldDto Text(string key, string path, string label, string? display = null)
        => Field(key, path, label, DataTypes.Text, display);

    public static DatasetFieldDto Person(string key, string path, string label)
        => Field(key, path, label, DataTypes.Text, DisplayTypes.Person);

    public static DatasetFieldDto Option(string key, string path, string label)
        => Field(key, path, label, DataTypes.Text, DisplayTypes.Option);

    public static DatasetFieldDto Money(string key, string path, string label)
        => Field(key, path, label, DataTypes.Money);

    public static DatasetFieldDto Int(string key, string path, string label)
        => Field(key, path, label, DataTypes.Integer);

    public static DatasetFieldDto Dec(string key, string path, string label)
        => Field(key, path, label, DataTypes.Decimal);

    public static DatasetFieldDto Pct(string key, string path, string label)
        => Field(key, path, label, DataTypes.Percent, DisplayTypes.Percent);

    public static DatasetFieldDto Date(string key, string path, string label, string? format = null)
        => Field(key, path, label, DataTypes.Date, dateFormat: format);

    public static DatasetFieldDto DateTime(string key, string path, string label, string? format = null)
        => Field(key, path, label, DataTypes.DateTime, dateFormat: format);

    public static DatasetFieldDto Bool(string key, string path, string label)
        => Field(key, path, label, DataTypes.Boolean, DisplayTypes.Checkbox);

    public static ModelOutputField Time(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Time, Label = label };

    public static ModelOutputField MonthTime()
        => new() { Key = "month_date", Role = FieldRoles.Time, Label = "Tháng", Format = "month" };

    public static ModelOutputField Dim(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Dimension, Label = label };

    public static ModelOutputField Id(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Id, Label = label };

    public static ModelOutputField Attr(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Attribute, Label = label };

    public static ModelOutputField Sum(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Measure, Label = label, DefaultAgg = Aggregations.Sum };

    public static ModelOutputField Avg(string key, string? label = null)
        => new() { Key = key, Role = FieldRoles.Measure, Label = label, DefaultAgg = Aggregations.Avg };

    public static ModelStep Calc(string key, string expr, string? dataType = null)
        => new() { Type = "calc", Key = key, Expr = expr, DataType = dataType };

    public static ModelStep Where(string expr) => new() { Type = "filter", Expr = expr };

    public static ModelStep MonthDate(string monthLabelField)
        => Calc("month_date", $"DATE(CONCAT('1/', REPLACE(REPLACE({monthLabelField}, 'Tháng ', ''), ' - ', '/')))", DataTypes.Date);

    public static QueryDimension D(string field, string? grain = null) => new() { Field = field, Grain = grain };

    public static QueryMeasure M(string field, string? agg = null, string? key = null) => new() { Field = field, Agg = agg, Key = key };

    public static QuerySort Desc(string field) => new() { Field = field, Dir = "desc" };

    public static QuerySort Asc(string field) => new() { Field = field, Dir = "asc" };

    public static QueryFilter Contains(string field, string value)
        => new() { Field = field, Op = FilterOperators.Contains, Value = JsonSerializer.SerializeToElement(value) };

    public static QueryFilter Eq(string field, object value)
        => new() { Field = field, Op = FilterOperators.Eq, Value = JsonSerializer.SerializeToElement(value) };

    public static QuerySpec Rows(IEnumerable<string> columns, QuerySort? sort = null, params QueryFilter[] filters) => new()
    {
        Mode = QueryModes.Rows,
        Dimensions = columns.Select(c => D(c)).ToList(),
        Sort = sort is null ? [] : [sort],
        Filters = filters.ToList(),
    };

    public static QuerySpec Agg(IEnumerable<QueryDimension> dimensions, IEnumerable<QueryMeasure> measures,
        IEnumerable<QuerySort>? sort = null, int? limit = null, QueryBreakdown? breakdown = null, params QueryFilter[] filters) => new()
        {
            Dimensions = dimensions.ToList(),
            Measures = measures.ToList(),
            Sort = sort?.ToList() ?? [],
            Limit = limit,
            Breakdown = breakdown,
            Filters = filters.ToList(),
        };

    public static QuerySpec KpiQuery(QueryMeasure value, QueryMeasure? target = null, string? compareOn = null, params QueryFilter[] filters) => new()
    {
        Measures = target is null ? [value] : [value, target],
        Comparison = compareOn is null ? null : new QueryComparison { Type = "previous_period", TimeField = compareOn },
        Filters = filters.ToList(),
    };

    public static SalesItemSpec Widget(string code, int x, int y, int w, int h, string? parent = null, string? tab = null)
        => new() { Widget = code, X = x, Y = y, W = w, H = h, Parent = parent, Tab = tab };

    public static SalesItemSpec Element(string type, object config, int x, int y, int w, int h,
        string? reference = null, string? parent = null, string? tab = null)
        => new() { Element = type, Config = config, X = x, Y = y, W = w, H = h, Ref = reference, Parent = parent, Tab = tab };

    public static SalesItemSpec Banner(string title, string description)
        => Element("banner", new
        {
            title,
            description,
            overlayColor = "#0e4d92",
            overlayOpacity = 0.92,
            align = "left",
            buttons = Array.Empty<object>(),
        }, 0, 0, 24, 4);

    public static SalesItemSpec Label(string text, int x, int y, int w, int h = 2, string color = "#d4380d",
        string level = "h3", string? parent = null, string? tab = null)
        => Element("label", new { text, level, color, align = "left" }, x, y, w, h, parent: parent, tab: tab);

    public static SalesItemSpec NavButton(string label, string icon, string page, int x, int y, int w, int h = 2)
        => Element("button", new
        {
            label,
            icon,
            style = "default",
            block = true,
            action = new { type = "open_dashboard", dashboard = page },
        }, x, y, w, h);

    public static SalesItemSpec LinkButton(string label, string icon, string url, int x, int y, int w, int h = 2, string target = "_self")
        => Element("button", new
        {
            label,
            icon,
            style = "default",
            block = true,
            action = new { type = "open_url", url, target },
        }, x, y, w, h);

    public static SalesItemSpec Tabs(string reference, int x, int y, int w, int h, params (string Key, string Title)[] tabs)
        => Element("tabs", new { tabs = tabs.Select(t => new { key = t.Key, title = t.Title }).ToArray() }, x, y, w, h, reference);

    public static SalesItemSpec Section(string reference, string title, int x, int y, int w, int h)
        => Element("section", new { title, background = "" }, x, y, w, h, reference);

    public static SalesFilterSpec Select(string key, string label, string optionsModel, string field, params string[] fields)
        => new(key, label, "select", optionsModel, field, fields.Length == 0 ? [field] : fields);

    public static SalesFilterSpec DateRange(string key, string label, params string[] fields)
        => new(key, label, "date_range", null, null, fields);

    public static SalesFilterSpec Search(string key, string label, params string[] fields)
        => new(key, label, "text", null, null, fields);

    public static SalesFilterSpec NumberRange(string key, string label, params string[] fields)
        => new(key, label, "number_range", null, null, fields);
}
