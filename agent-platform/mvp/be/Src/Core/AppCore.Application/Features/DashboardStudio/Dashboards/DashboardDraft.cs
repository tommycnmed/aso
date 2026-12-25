using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DashboardStudio.Dashboards;

public sealed record DashboardDraft
{
    public List<DashboardDraftItem> Items { get; init; } = [];

    public List<DashboardDraftFilter> Filters { get; init; } = [];

    public JsonElement? Settings { get; init; }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static DashboardDraft Parse(string? json)
        => string.IsNullOrWhiteSpace(json) || json.Trim() == "{}"
            ? new DashboardDraft()
            : JsonSerializer.Deserialize<DashboardDraft>(json, JsonOptions) ?? new DashboardDraft();

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

public sealed record DashboardDraftItem
{
    public Guid Id { get; init; }

    public string Type { get; init; } = null!;

    public Guid? WidgetId { get; init; }

    public int? WidgetVersion { get; init; }

    public string? ElementType { get; init; }

    public string? FilterKey { get; init; }

    public Guid? FormId { get; init; }

    public Guid? ParentId { get; init; }

    public string? TabKey { get; init; }

    public JsonElement? Config { get; init; }

    public ItemLayout Layout { get; init; } = new();

    public ItemVisibility? Visibility { get; init; }

    public bool Locked { get; init; }
}

public sealed record ItemLayout
{
    public GridRect Lg { get; init; } = new();

    public GridRect? Md { get; init; }

    public GridRect? Sm { get; init; }
}

public sealed record GridRect
{
    public int X { get; init; }
    public int Y { get; init; }
    public int W { get; init; } = 6;
    public int H { get; init; } = 6;
}

public sealed record ItemVisibility
{
    public bool Hidden { get; init; }

    public List<string> HideOn { get; init; } = [];

    public List<string> Departments { get; init; } = [];

    public List<string> Roles { get; init; } = [];

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public JsonElement? FilterCondition { get; init; }
}

public sealed record DashboardDraftFilter
{
    public string Key { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string Type { get; init; } = null!;

    public FilterOptionsSource? OptionsSource { get; init; }

    public JsonElement? Default { get; init; }

    public List<string> DependsOn { get; init; } = [];

    public bool Required { get; init; }

    public string Placement { get; init; } = "bar";

    public List<FilterMapping> Mappings { get; init; } = [];
}

public sealed record FilterOptionsSource
{
    public Guid? ModelId { get; init; }
    public string? Field { get; init; }
    public List<FilterStaticOption>? Options { get; init; }
}

public sealed record FilterStaticOption(string Value, string Label);

public sealed record FilterMapping
{
    public Guid ItemId { get; init; }

    public string? Field { get; init; }

    public bool Ignore { get; init; }
}

public static class DashboardFilterTypes
{
    public const string DateRange = "date_range";
    public const string Select = "select";
    public const string MultiSelect = "multi_select";
    public const string NumberRange = "number_range";
    public const string Text = "text";
    public const string Boolean = "boolean";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { DateRange, Select, MultiSelect, NumberRange, Text, Boolean };
}

public static partial class DashboardLayoutRules
{
    public const int Columns = 24;
    public const int MaxItems = 200;
    public const int MaxTables = 10;
    public const int MaxPivots = 10;
    public const int MaxFilters = 20;
    public const int MaxIframes = 10;
    public const int MaxTabsPerBlock = 20;

    private static readonly IReadOnlySet<string> TableTypes = new HashSet<string> { WidgetTypes.Table, WidgetTypes.SummaryTable, WidgetTypes.List };
    private static readonly IReadOnlySet<string> ContainerTypes = new HashSet<string> { "section", "tabs" };
    private static readonly IReadOnlySet<string> Breakpoints = new HashSet<string> { "lg", "md", "sm" };

    public static (int W, int H) MinSize(DashboardDraftItem item, string? widgetType) => item.Type switch
    {
        DashboardItemTypes.Widget => widgetType switch
        {
            WidgetTypes.Kpi or WidgetTypes.Gauge => (4, 3),
            WidgetTypes.Table or WidgetTypes.SummaryTable or WidgetTypes.Pivot => (8, 6),
            WidgetTypes.List => (6, 4),
            WidgetTypes.Text => (2, 1),
            WidgetTypes.Html => (2, 2),
            _ => (6, 6),
        },
        DashboardItemTypes.Filter => (3, 2),
        DashboardItemTypes.FormEmbed => (8, 6),
        _ => item.ElementType switch
        {
            "banner" => (12, 4),
            "section" or "tabs" => (6, 4),
            "iframe" => (6, 6),
            "image" => (2, 2),
            "rich_text" or "html" => (2, 2),
            _ => (1, 1),
        },
    };

    public static List<string> Validate(DashboardDraft draft, IReadOnlyDictionary<Guid, string> widgetTypes)
    {
        var issues = new List<string>();
        if (draft.Items.Count > MaxItems)
            issues.Add($"Tối đa {MaxItems} item mỗi dashboard.");

        var ids = new HashSet<Guid>();
        var byId = new Dictionary<Guid, DashboardDraftItem>();
        foreach (var item in draft.Items)
        {
            if (item.Id == Guid.Empty || !ids.Add(item.Id))
                issues.Add("Mỗi item cần id duy nhất.");
            else
                byId[item.Id] = item;
        }

        var filterKeys = draft.Filters.Select(f => f.Key).ToHashSet();
        foreach (var item in draft.Items)
        {
            var name = Describe(item);
            string? widgetType = null;
            switch (item.Type)
            {
                case DashboardItemTypes.Widget:
                    if (item.WidgetId is not { } wid || !widgetTypes.TryGetValue(wid, out widgetType))
                        issues.Add($"{name}: widget không tồn tại hoặc đã bị xoá.");
                    break;
                case DashboardItemTypes.Element:
                    if (!ElementTypes.All.Contains(item.ElementType ?? ""))
                        issues.Add($"{name}: loại phần tử '{item.ElementType}' không hợp lệ.");
                    break;
                case DashboardItemTypes.Filter:
                    if (item.FilterKey is null || !filterKeys.Contains(item.FilterKey))
                        issues.Add($"{name}: filter '{item.FilterKey}' chưa được khai báo.");
                    break;
                case DashboardItemTypes.FormEmbed:
                    if (item.FormId is null)
                        issues.Add($"{name}: chọn form để nhúng.");
                    break;
                default:
                    issues.Add($"Loại item '{item.Type}' không hợp lệ.");
                    continue;
            }

            CheckRect(issues, name, item.Layout.Lg, MinSize(item, widgetType), Columns);
            if (item.Layout.Md is { } md)
                CheckRect(issues, $"{name} (tablet)", md, (1, 1), 12);

            if (item.ParentId is { } parentId)
            {
                if (!byId.TryGetValue(parentId, out var parent) || parent.Type != DashboardItemTypes.Element || !ContainerTypes.Contains(parent.ElementType ?? ""))
                    issues.Add($"{name}: item cha phải là Section hoặc Tabs.");
                else
                {
                    if (ContainerTypes.Contains(item.ElementType ?? ""))
                        issues.Add($"{name}: không lồng Section/Tabs trong Section/Tabs.");
                    if (parent.ElementType == "tabs" && !TabKeys(parent).Contains(item.TabKey ?? ""))
                        issues.Add($"{name}: chọn tab của khối Tabs chứa nó.");
                }
            }

            if (item.Visibility?.HideOn.Any(b => !Breakpoints.Contains(b)) == true)
                issues.Add($"{name}: breakpoint ẩn chỉ nhận lg, md, sm.");
            if (item.Visibility is { From: { } from, To: { } to } && from > to)
                issues.Add($"{name}: lịch hiển thị có ngày bắt đầu sau ngày kết thúc.");
        }

        foreach (var tabs in draft.Items.Where(i => i.ElementType == "tabs"))
            if (TabKeys(tabs).Count is 0 or > MaxTabsPerBlock)
                issues.Add($"{Describe(tabs)}: cần 1–{MaxTabsPerBlock} tab.");

        var types = draft.Items.Where(i => i.WidgetId is not null && widgetTypes.ContainsKey(i.WidgetId.Value))
            .Select(i => widgetTypes[i.WidgetId!.Value]).ToList();
        if (types.Count(TableTypes.Contains) > MaxTables)
            issues.Add($"Tối đa {MaxTables} bảng / danh sách mỗi dashboard.");
        if (types.Count(t => t == WidgetTypes.Pivot) > MaxPivots)
            issues.Add($"Tối đa {MaxPivots} pivot mỗi dashboard.");
        if (draft.Items.Count(i => i.ElementType == "iframe") > MaxIframes)
            issues.Add($"Tối đa {MaxIframes} iframe mỗi dashboard.");

        ValidateFilters(draft, byId, issues);
        return issues.Distinct().ToList();
    }

    private static void ValidateFilters(DashboardDraft draft, Dictionary<Guid, DashboardDraftItem> byId, List<string> issues)
    {
        if (draft.Filters.Count > MaxFilters)
            issues.Add($"Tối đa {MaxFilters} filter mỗi dashboard.");
        var keys = new HashSet<string>();
        foreach (var filter in draft.Filters)
        {
            if (!FilterKeyPattern().IsMatch(filter.Key ?? ""))
                issues.Add($"Mã filter '{filter.Key}' chỉ gồm chữ thường, số, gạch dưới.");
            else if (!keys.Add(filter.Key!))
                issues.Add($"Mã filter '{filter.Key}' bị trùng.");
            if (string.IsNullOrWhiteSpace(filter.Label))
                issues.Add($"Filter '{filter.Key}': nhập nhãn.");
            if (!DashboardFilterTypes.All.Contains(filter.Type ?? ""))
                issues.Add($"Filter '{filter.Key}': loại '{filter.Type}' không hợp lệ.");
            if (filter.Placement is not ("bar" or "inline"))
                issues.Add($"Filter '{filter.Key}': vị trí chỉ nhận bar hoặc inline.");
            foreach (var mapping in filter.Mappings)
            {
                if (!byId.TryGetValue(mapping.ItemId, out var item) || item.Type != DashboardItemTypes.Widget)
                    issues.Add($"Filter '{filter.Key}': ánh xạ tới item không phải widget.");
                else if (!mapping.Ignore && string.IsNullOrWhiteSpace(mapping.Field))
                    issues.Add($"Filter '{filter.Key}': chọn trường cho {Describe(item)} hoặc đánh dấu không áp dụng.");
            }
        }
        foreach (var filter in draft.Filters)
            foreach (var parent in filter.DependsOn)
                if (parent == filter.Key || !keys.Contains(parent))
                    issues.Add($"Filter '{filter.Key}': phụ thuộc '{parent}' không hợp lệ.");
    }

    private static void CheckRect(List<string> issues, string name, GridRect rect, (int W, int H) min, int columns)
    {
        if (rect.X < 0 || rect.Y < 0)
            issues.Add($"{name}: vị trí không được âm.");
        if (rect.W < min.W || rect.H < min.H)
            issues.Add($"{name}: kích thước tối thiểu {min.W} × {min.H} (đang {rect.W} × {rect.H}).");
        if (rect.X + rect.W > columns)
            issues.Add($"{name}: vượt quá {columns} cột.");
    }

    public static HashSet<string> TabKeys(DashboardDraftItem tabs)
    {
        var keys = new HashSet<string>();
        if (tabs.Config is { ValueKind: JsonValueKind.Object } cfg && cfg.TryGetProperty("tabs", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var tab in list.EnumerateArray())
                if (tab.ValueKind == JsonValueKind.Object && tab.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String)
                    keys.Add(k.GetString()!);
        return keys;
    }

    public static string Describe(DashboardDraftItem item)
    {
        string? title = null;
        if (item.Config is { ValueKind: JsonValueKind.Object } cfg && cfg.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
            title = t.GetString();
        var kind = item.Type == DashboardItemTypes.Element ? item.ElementType : item.Type;
        return string.IsNullOrWhiteSpace(title) ? $"Item {kind}" : $"Item \"{title}\"";
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,49}$")]
    private static partial Regex FilterKeyPattern();
}
