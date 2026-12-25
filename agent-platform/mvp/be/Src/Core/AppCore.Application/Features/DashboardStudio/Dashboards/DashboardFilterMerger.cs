using AppCore.Application.Features.DataStudio.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AppCore.Application.Features.DashboardStudio.Dashboards;

public static class DashboardFilterMerger
{
    public sealed record MergeResult(QuerySpec Spec, List<string> AppliedFilters, List<string> MissingRequired);

    public static MergeResult Apply(QuerySpec spec, Guid itemId, IReadOnlyList<DashboardDraftFilter> filters,
        IReadOnlyDictionary<string, JsonElement>? values)
    {
        var added = new List<QueryFilter>();
        var applied = new List<string>();
        var missing = new List<string>();
        foreach (var filter in filters)
        {
            var mapping = filter.Mappings.FirstOrDefault(m => m.ItemId == itemId);
            if (mapping is null || mapping.Ignore || string.IsNullOrWhiteSpace(mapping.Field))
                continue;

            var value = values is not null && values.TryGetValue(filter.Key, out var v) && HasValue(v) ? v
                : filter.Default is { } d && HasValue(d) ? d : (JsonElement?)null;
            if (value is null)
            {
                if (filter.Required)
                    missing.Add(filter.Label);
                continue;
            }

            var clauses = ToClauses(filter.Type, mapping.Field!, value.Value);
            if (clauses.Count == 0)
                continue;
            added.AddRange(clauses);
            applied.Add(filter.Key);
        }

        return new MergeResult(added.Count == 0 ? spec : spec with { Filters = [.. spec.Filters, .. added] }, applied, missing);
    }

    public static bool HasValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => false,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Array => value.EnumerateArray().Any(HasValue),
        JsonValueKind.Object => value.EnumerateObject().Any(p => HasValue(p.Value)),
        _ => true,
    };

    public static List<QueryFilter> ToClauses(string type, string field, JsonElement value)
    {
        QueryFilter F(string op, object? v) => new() { Field = field, Op = op, Value = v is null ? null : JsonSerializer.SerializeToElement(v) };
        var result = new List<QueryFilter>();
        switch (type)
        {
            case DashboardFilterTypes.DateRange:
                if (value.ValueKind == JsonValueKind.String)
                    result.Add(F(FilterOperators.Relative, value.GetString()));
                else if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("preset", out var preset) && preset.ValueKind == JsonValueKind.String)
                    result.Add(F(FilterOperators.Relative, preset.GetString()));
                else
                    AddRange(result, field, Bounds(value));
                break;

            case DashboardFilterTypes.NumberRange:
                AddRange(result, field, Bounds(value));
                break;

            case DashboardFilterTypes.MultiSelect:
            case DashboardFilterTypes.Select:
                if (value.ValueKind == JsonValueKind.Array)
                {
                    var items = value.EnumerateArray().Where(HasValue).Select(e => e.Clone()).ToList();
                    if (items.Count == 1)
                        result.Add(new QueryFilter { Field = field, Op = FilterOperators.Eq, Value = items[0] });
                    else if (items.Count > 1)
                        result.Add(new QueryFilter { Field = field, Op = FilterOperators.In, Value = JsonSerializer.SerializeToElement(items) });
                }
                else
                    result.Add(new QueryFilter { Field = field, Op = FilterOperators.Eq, Value = value.Clone() });
                break;

            case DashboardFilterTypes.Text:
                if (value.ValueKind == JsonValueKind.String)
                    result.Add(F(FilterOperators.Contains, value.GetString()!.Trim()));
                break;

            case DashboardFilterTypes.Boolean:
                if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    result.Add(new QueryFilter { Field = field, Op = FilterOperators.Eq, Value = value.Clone() });
                break;
        }
        return result;
    }

    private static (JsonElement? From, JsonElement? To) Bounds(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            var arr = value.EnumerateArray().ToList();
            return (arr.Count > 0 && HasValue(arr[0]) ? arr[0].Clone() : null, arr.Count > 1 && HasValue(arr[1]) ? arr[1].Clone() : null);
        }
        if (value.ValueKind == JsonValueKind.Object)
        {
            JsonElement? Get(string name) => value.TryGetProperty(name, out var p) && HasValue(p) ? p.Clone() : null;
            return (Get("from") ?? Get("min"), Get("to") ?? Get("max"));
        }
        return (value.Clone(), null);
    }

    private static void AddRange(List<QueryFilter> result, string field, (JsonElement? From, JsonElement? To) bounds)
    {
        switch (bounds)
        {
            case ({ } from, { } to):
                result.Add(new QueryFilter { Field = field, Op = FilterOperators.Between, Value = JsonSerializer.SerializeToElement(new[] { from, to }) });
                break;
            case ({ } from, null):
                result.Add(new QueryFilter { Field = field, Op = FilterOperators.Gte, Value = from });
                break;
            case (null, { } to):
                result.Add(new QueryFilter { Field = field, Op = FilterOperators.Lte, Value = to });
                break;
        }
    }
}
