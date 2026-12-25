using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Enums;
using Json.Schema;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.Forms;

public sealed record FormDefinition
{
    public List<FormField> Fields { get; init; } = [];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static FormDefinition Parse(string? json)
        => string.IsNullOrWhiteSpace(json) || json.Trim() == "{}"
            ? new FormDefinition()
            : JsonSerializer.Deserialize<FormDefinition>(json, JsonOptions) ?? new FormDefinition();

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public IEnumerable<FormField> InputFields => Fields.Where(f => FormFieldTypes.IsInput(f.Type));
}

public sealed record FormField
{
    public string Key { get; init; } = null!;

    public string Type { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string? Placeholder { get; init; }

    public string? Help { get; init; }

    public bool Required { get; init; }

    public string Width { get; init; } = "full";

    public decimal? Min { get; init; }

    public decimal? Max { get; init; }

    public int? MinLength { get; init; }

    public int? MaxLength { get; init; }

    public string? Pattern { get; init; }

    public decimal? Step { get; init; }

    public string? Unit { get; init; }

    public JsonElement? Default { get; init; }

    public FormShowIf? ShowIf { get; init; }

    public List<FormOption>? Options { get; init; }

    public FormOptionsSource? OptionsSource { get; init; }

    public List<string>? Accept { get; init; }

    public int? MaxFiles { get; init; }

    public decimal? MaxSizeMb { get; init; }

    public int? MinRows { get; init; }

    public int? MaxRows { get; init; }

    public List<FormField>? Columns { get; init; }

    public string? Content { get; init; }

    public bool Hidden { get; init; }

    public bool ReadOnly { get; init; }
}

public sealed record FormShowIf
{
    public string Field { get; init; } = null!;
    public string Op { get; init; } = "eq";
    public JsonElement? Value { get; init; }
}

public sealed record FormOption(string Value, string Label);

public sealed record FormOptionsSource
{
    public Guid ModelId { get; init; }
    public string Field { get; init; } = null!;
}

public sealed record FormSettings
{
    public List<string> SubmitDepartments { get; init; } = [];

    public List<string> SubmitRoles { get; init; } = [];

    public bool AllowUpdate { get; init; } = true;

    public string EditScope { get; init; } = "own";

    public string? SuccessMessage { get; init; }

    public string SubmitLabel { get; init; } = "Lưu";

    public static FormSettings Parse(string? json)
        => string.IsNullOrWhiteSpace(json) ? new FormSettings() : JsonSerializer.Deserialize<FormSettings>(json, FormDefinition.JsonOptions) ?? new FormSettings();
}

public static class FormFieldTypes
{
    public static readonly IReadOnlySet<string> Text = new HashSet<string> { "text", "textarea", "email", "phone", "url" };
    public static readonly IReadOnlySet<string> Number = new HashSet<string> { "integer", "decimal", "money", "percent" };
    public static readonly IReadOnlySet<string> Temporal = new HashSet<string> { "date", "datetime", "date_range" };
    public static readonly IReadOnlySet<string> SingleChoice = new HashSet<string> { "select", "radio" };
    public static readonly IReadOnlySet<string> MultiChoice = new HashSet<string> { "multi_select", "checkbox" };
    public static readonly IReadOnlySet<string> System = new HashSet<string> { "user", "department", "sub_tenant" };
    public static readonly IReadOnlySet<string> Other = new HashSet<string> { "switch", "file", "rating", "repeater" };
    public static readonly IReadOnlySet<string> Layout = new HashSet<string> { "section", "divider", "description" };

    public static readonly IReadOnlySet<string> All = Text.Concat(Number).Concat(Temporal).Concat(SingleChoice).Concat(MultiChoice)
        .Concat(System).Concat(Other).Concat(Layout).ToHashSet();

    public static bool IsInput(string? type) => type is not null && All.Contains(type) && !Layout.Contains(type);

    public static bool IsChoice(string type) => SingleChoice.Contains(type) || MultiChoice.Contains(type);
}

public static partial class FormRules
{
    public const int MaxFields = 200;
    public const int MaxRepeaterRows = 500;

    public const string MetaPrefix = "meta_";

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[a-z][a-z0-9_-]{0,99}$")]
    public static partial Regex CodePattern();

    private static readonly IReadOnlySet<string> Widths = new HashSet<string> { "full", "half", "third" };
    private static readonly IReadOnlySet<string> ShowIfOps = new HashSet<string> { "eq", "neq", "in", "not_empty", "empty" };

    public static List<string> Validate(FormDefinition definition)
    {
        var issues = new List<string>();
        if (definition.Fields.Count > MaxFields)
            issues.Add($"Form tối đa {MaxFields} trường.");
        if (!definition.InputFields.Any())
            issues.Add("Form cần ít nhất một trường nhập liệu.");

        var seen = new HashSet<string>();
        foreach (var field in definition.Fields)
        {
            ValidateField(field, issues, seen, inRepeater: false);
            if (field.ShowIf is { } cond)
            {
                if (!ShowIfOps.Contains(cond.Op))
                    issues.Add($"'{field.Label}': điều kiện hiển thị '{cond.Op}' không hợp lệ.");
                if (!seen.Contains(cond.Field) || cond.Field == field.Key)
                    issues.Add($"'{field.Label}': điều kiện hiển thị phải dựa trên một trường đứng trước.");
            }
        }
        return issues.Distinct().ToList();
    }

    private static void ValidateField(FormField field, List<string> issues, HashSet<string> seen, bool inRepeater)
    {
        var name = string.IsNullOrWhiteSpace(field.Label) ? field.Key ?? "(không tên)" : field.Label;
        if (!FormFieldTypes.All.Contains(field.Type ?? ""))
        {
            issues.Add($"'{name}': loại trường '{field.Type}' không hợp lệ.");
            return;
        }
        if (!Widths.Contains(field.Width ?? "full"))
            issues.Add($"'{name}': độ rộng chỉ nhận full, half, third.");
        if (FormFieldTypes.Layout.Contains(field.Type))
        {
            if (inRepeater)
                issues.Add($"Bảng lặp không chứa phần tử bố cục ('{name}').");
            return;
        }
        if (string.IsNullOrWhiteSpace(field.Label) || field.Label.Length > 200)
            issues.Add($"Trường '{field.Key}' cần nhãn (tối đa 200 ký tự).");
        if (!KeyPattern().IsMatch(field.Key ?? ""))
            issues.Add($"Mã trường '{field.Key}' gồm chữ thường, số, gạch dưới, bắt đầu bằng chữ (tối đa 63 ký tự).");
        else if (!inRepeater && field.Key!.StartsWith(MetaPrefix))
            issues.Add($"Mã trường '{field.Key}': tiền tố '{MetaPrefix}' dành cho trường hệ thống (thời gian gửi, người gửi).");
        else if (!seen.Add(field.Key!))
            issues.Add($"Mã trường '{field.Key}' bị trùng.");

        if (field.Min is { } min && field.Max is { } max && min > max)
            issues.Add($"'{name}': giá trị tối thiểu lớn hơn tối đa.");
        if (field.MinLength is { } minLen && field.MaxLength is { } maxLen && minLen > maxLen)
            issues.Add($"'{name}': độ dài tối thiểu lớn hơn tối đa.");
        if (!string.IsNullOrEmpty(field.Pattern))
        {
            try
            {
                _ = new Regex(field.Pattern, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException)
            {
                issues.Add($"'{name}': biểu thức chính quy không hợp lệ.");
            }
        }

        if (FormFieldTypes.IsChoice(field.Type))
        {
            var hasStatic = field.Options is { Count: > 0 };
            var hasSource = field.OptionsSource is { ModelId: var m, Field: var f } && m != Guid.Empty && !string.IsNullOrWhiteSpace(f);
            if (!hasStatic && !hasSource)
                issues.Add($"'{name}': cần danh sách lựa chọn hoặc nguồn từ Data Model.");
            if (hasStatic && field.Options!.Select(o => o.Value).Distinct().Count() != field.Options!.Count)
                issues.Add($"'{name}': giá trị lựa chọn bị trùng.");
        }

        if (field.Type == "repeater")
        {
            if (inRepeater)
                issues.Add($"Không lồng bảng lặp trong bảng lặp ('{name}').");
            if (field.Columns is not { Count: > 0 })
                issues.Add($"Bảng lặp '{name}' cần ít nhất một cột.");
            if (field.MaxRows is > MaxRepeaterRows || (field.MinRows is { } r1 && field.MaxRows is { } r2 && r1 > r2))
                issues.Add($"Bảng lặp '{name}': số dòng không hợp lệ (tối đa {MaxRepeaterRows}).");
            var columnKeys = new HashSet<string>();
            foreach (var column in field.Columns ?? [])
                ValidateField(column, issues, columnKeys, inRepeater: true);
        }
    }

    public static List<string> CheckCompatibility(FormDefinition previous, FormDefinition next)
    {
        var before = previous.InputFields.ToDictionary(f => f.Key);
        return next.InputFields
            .Where(f => before.TryGetValue(f.Key, out var old) && StorageOf(old).DataType != StorageOf(f).DataType)
            .Select(f => $"Trường '{f.Label}' ({f.Key}) đã xuất bản với kiểu lưu {StorageOf(before[f.Key]).DataType} — không đổi sang {StorageOf(f).DataType}; hãy tạo trường mới.")
            .ToList();
    }

    public sealed record Storage(string DataType, string? DisplayType);

    public static Storage StorageOf(FormField field) => field.Type switch
    {
        "text" or "textarea" => new(DataTypes.Text, null),
        "email" => new(DataTypes.Text, DisplayTypes.Email),
        "phone" => new(DataTypes.Text, DisplayTypes.Phone),
        "url" => new(DataTypes.Text, DisplayTypes.Url),
        "integer" => new(DataTypes.Integer, null),
        "decimal" => new(DataTypes.Decimal, null),
        "money" => new(DataTypes.Money, DisplayTypes.Currency),
        "percent" => new(DataTypes.Percent, DisplayTypes.Percent),
        "date" => new(DataTypes.Date, null),
        "datetime" => new(DataTypes.DateTime, null),
        "select" or "radio" => new(DataTypes.Text, DisplayTypes.Option),
        "multi_select" or "checkbox" => new(DataTypes.Json, DisplayTypes.MultiOption),
        "switch" => new(DataTypes.Boolean, DisplayTypes.Checkbox),
        "rating" => new(DataTypes.Integer, DisplayTypes.Rating),
        "user" => new(DataTypes.Text, DisplayTypes.Person),
        "department" or "sub_tenant" => new(DataTypes.Text, null),
        "file" => new(DataTypes.Json, DisplayTypes.Attachment),
        _ => new(DataTypes.Json, null),
    };

    public static JsonObject BuildJsonSchema(FormDefinition definition)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        var conditions = new JsonArray();
        var byKey = definition.InputFields.ToDictionary(f => f.Key);

        foreach (var field in definition.InputFields)
        {
            properties[field.Key] = FieldSchema(field);
            if (!field.Required || field.Hidden)
                continue;
            if (field.ShowIf is { } cond && byKey.TryGetValue(cond.Field, out var dependency))
                conditions.Add(new JsonObject { ["if"] = ConditionSchema(cond, dependency), ["then"] = new JsonObject { ["required"] = new JsonArray(field.Key) } });
            else
                required.Add(field.Key);
        }

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = false,
        };
        if (required.Count > 0)
            schema["required"] = required;
        if (conditions.Count > 0)
            schema["allOf"] = conditions;
        return schema;
    }

    private static JsonObject FieldSchema(FormField field)
    {
        var s = new JsonObject();
        switch (field.Type)
        {
            case "text" or "textarea" or "email" or "phone" or "url":
                s["type"] = "string";
                if (field.MinLength is { } minLen) s["minLength"] = minLen;
                if (field.MaxLength is { } maxLen) s["maxLength"] = maxLen;
                var pattern = field.Pattern ?? field.Type switch
                {
                    "email" => @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
                    "phone" => @"^\+?[0-9 .\-()]{6,20}$",
                    "url" => @"^https?://\S+$",
                    _ => null,
                };
                if (pattern is not null) s["pattern"] = pattern;
                break;
            case "integer" or "rating":
                s["type"] = "integer";
                AddRange(s, field.Min ?? (field.Type == "rating" ? 0 : null), field.Max ?? (field.Type == "rating" ? 5 : null));
                break;
            case "decimal" or "money" or "percent":
                s["type"] = "number";
                AddRange(s, field.Min, field.Max);
                break;
            case "date":
                s["type"] = "string";
                s["pattern"] = DatePattern;
                break;
            case "datetime":
                s["type"] = "string";
                s["pattern"] = DateTimePattern;
                break;
            case "date_range":
                s["type"] = "array";
                s["minItems"] = 2;
                s["maxItems"] = 2;
                s["items"] = new JsonObject { ["type"] = new JsonArray("string", "null"), ["pattern"] = DatePattern };
                break;
            case "select" or "radio":
                s["type"] = "string";
                if (field.Options is { Count: > 0 } single) s["enum"] = new JsonArray(single.Select(o => (JsonNode)o.Value).ToArray());
                break;
            case "multi_select" or "checkbox":
                s["type"] = "array";
                s["uniqueItems"] = true;
                var item = new JsonObject { ["type"] = "string" };
                if (field.Options is { Count: > 0 } multi) item["enum"] = new JsonArray(multi.Select(o => (JsonNode)o.Value).ToArray());
                s["items"] = item;
                if (field.Required) s["minItems"] = 1;
                break;
            case "switch":
                s["type"] = "boolean";
                break;
            case "user" or "sub_tenant":
                s["type"] = "string";
                s["pattern"] = GuidPattern;
                break;
            case "department":
                s["type"] = "string";
                s["enum"] = new JsonArray(DepartmentEnums.Codes.Select(c => (JsonNode)c).ToArray());
                break;
            case "file":
                s["type"] = "array";
                s["maxItems"] = field.MaxFiles ?? 5;
                s["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["required"] = new JsonArray("id", "name"),
                    ["properties"] = new JsonObject
                    {
                        ["id"] = new JsonObject { ["type"] = "string", ["pattern"] = GuidPattern },
                        ["name"] = new JsonObject { ["type"] = "string", ["maxLength"] = 255 },
                        ["size"] = new JsonObject { ["type"] = "integer" },
                        ["contentType"] = new JsonObject { ["type"] = "string" },
                    },
                    ["additionalProperties"] = false,
                };
                if (field.Required) s["minItems"] = 1;
                break;
            case "repeater":
                var rowProps = new JsonObject();
                var rowRequired = new JsonArray();
                foreach (var column in field.Columns ?? [])
                {
                    if (!FormFieldTypes.IsInput(column.Type)) continue;
                    rowProps[column.Key] = FieldSchema(column);
                    if (column.Required) rowRequired.Add(column.Key);
                }
                var row = new JsonObject { ["type"] = "object", ["properties"] = rowProps, ["additionalProperties"] = false };
                if (rowRequired.Count > 0) row["required"] = rowRequired;
                s["type"] = "array";
                s["items"] = row;
                s["minItems"] = field.MinRows ?? (field.Required ? 1 : 0);
                s["maxItems"] = Math.Min(field.MaxRows ?? MaxRepeaterRows, MaxRepeaterRows);
                break;
        }

        if (!field.Required && s["type"] is JsonValue type)
            s["type"] = new JsonArray(type.GetValue<string>(), "null");
        return s;
    }

    private static void AddRange(JsonObject s, decimal? min, decimal? max)
    {
        if (min is { } a) s["minimum"] = a;
        if (max is { } b) s["maximum"] = b;
    }

    private static JsonObject ConditionSchema(FormShowIf cond, FormField dependency)
    {
        var isArray = FormFieldTypes.MultiChoice.Contains(dependency.Type);
        JsonNode? Value(JsonElement? v) => v is { } e ? JsonNode.Parse(e.GetRawText()) : null;
        JsonObject Has(JsonObject inner) => new() { ["required"] = new JsonArray(cond.Field), ["properties"] = new JsonObject { [cond.Field] = inner } };
        var empty = new JsonObject { ["enum"] = new JsonArray(null, "", new JsonArray()) };

        return cond.Op switch
        {
            "eq" => Has(isArray ? new JsonObject { ["contains"] = new JsonObject { ["const"] = Value(cond.Value) } } : new JsonObject { ["const"] = Value(cond.Value) }),
            "neq" => new JsonObject { ["not"] = Has(isArray ? new JsonObject { ["contains"] = new JsonObject { ["const"] = Value(cond.Value) } } : new JsonObject { ["const"] = Value(cond.Value) }) },
            "in" => Has(new JsonObject { ["enum"] = cond.Value is { ValueKind: JsonValueKind.Array } arr ? JsonNode.Parse(arr.GetRawText()) : new JsonArray(Value(cond.Value)) }),
            "not_empty" => Has(new JsonObject { ["not"] = empty }),
            _ => new JsonObject { ["not"] = Has(new JsonObject { ["not"] = empty.DeepClone() }) },
        };
    }

    private const string DatePattern = @"^\d{4}-\d{2}-\d{2}$";
    private const string DateTimePattern = @"^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:?\d{2})?$";
    private const string GuidPattern = "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$";

    public static HashSet<string> VisibleKeys(FormDefinition definition, IReadOnlyDictionary<string, JsonElement> values)
    {
        var visible = new HashSet<string>();
        foreach (var field in definition.InputFields)
        {
            if (field.ShowIf is not { } cond)
            {
                visible.Add(field.Key);
                continue;
            }
            var has = visible.Contains(cond.Field) && values.TryGetValue(cond.Field, out var v) ? v : (JsonElement?)null;
            if (Matches(cond, has))
                visible.Add(field.Key);
        }
        return visible;
    }

    public static bool Matches(FormShowIf cond, JsonElement? value)
    {
        bool IsEmpty(JsonElement? v) => v is null || v.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            || (v.Value.ValueKind == JsonValueKind.String && v.Value.GetString() == "")
            || (v.Value.ValueKind == JsonValueKind.Array && v.Value.GetArrayLength() == 0);
        bool Equal(JsonElement a, JsonElement b) => JsonElement.DeepEquals(a, b)
            || (a.ValueKind == JsonValueKind.Number && b.ValueKind == JsonValueKind.Number && a.GetDecimal() == b.GetDecimal());
        bool Eq(JsonElement? v, JsonElement? target)
        {
            if (v is not { } val || target is not { } t)
                return false;
            return val.ValueKind == JsonValueKind.Array ? val.EnumerateArray().Any(x => Equal(x, t)) : Equal(val, t);
        }

        return cond.Op switch
        {
            "eq" => Eq(value, cond.Value),
            "neq" => !Eq(value, cond.Value),
            "in" => cond.Value is { ValueKind: JsonValueKind.Array } list && list.EnumerateArray().Any(t => Eq(value, t)),
            "not_empty" => !IsEmpty(value),
            "empty" => IsEmpty(value),
            _ => false,
        };
    }

    public static (Dictionary<string, JsonElement> Values, List<Error> Errors) ValidateSubmission(FormDefinition definition, JsonSchema schema,
        IReadOnlyDictionary<string, JsonElement> input)
    {
        var visible = VisibleKeys(definition, input);
        var values = input
            .Where(kv => !kv.Key.StartsWith('_') && (visible.Contains(kv.Key) || !definition.InputFields.Any(f => f.Key == kv.Key)))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        var errors = new List<Error>();
        foreach (var unknown in values.Keys.Where(k => !definition.InputFields.Any(f => f.Key == k)).ToList())
        {
            errors.Add(new Error(ErrorCode.FieldDataInvalid, $"Trường '{unknown}' không có trong form.", unknown));
            values.Remove(unknown);
        }

        foreach (var key in values.Keys.ToList())
            if (values[key].ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                || (values[key].ValueKind == JsonValueKind.String && values[key].GetString()!.Trim() == ""))
                values.Remove(key);

        var instance = JsonSerializer.SerializeToElement(values);
        var result = schema.Evaluate(instance, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (!result.IsValid)
        {
            var byKey = definition.InputFields.ToDictionary(f => f.Key);
            foreach (var detail in result.Details.Where(d => d.Errors is { Count: > 0 }))
            {
                var pointer = detail.InstanceLocation.ToString();
                var segments = pointer.Split('/', StringSplitOptions.RemoveEmptyEntries);
                foreach (var (keyword, message) in detail.Errors!)
                {
                    if (keyword == "required")
                    {
                        foreach (var missing in MissingRequired(definition, values, visible, segments))
                            errors.Add(new Error(ErrorCode.FieldDataInvalid, $"{missing.Label} là bắt buộc.", missing.Path));
                        continue;
                    }
                    if (keyword is "allOf" or "anyOf" or "oneOf" or "if" or "then" or "properties" or "items")
                        continue;
                    if (segments.Length == 0)
                    {
                        if (keyword != "additionalProperties")
                            errors.Add(new Error(ErrorCode.FieldDataInvalid, message, null));
                        continue;
                    }
                    var field = byKey.GetValueOrDefault(Uri.UnescapeDataString(segments[0]));
                    var column = field?.Type == "repeater" && segments.Length >= 3 ? field.Columns?.FirstOrDefault(c => c.Key == segments[2]) : null;
                    var target = column ?? field;
                    var label = column is not null ? $"{field!.Label} — dòng {int.Parse(segments[1], CultureInfo.InvariantCulture) + 1}, {column.Label}" : field?.Label ?? segments[0];
                    errors.Add(new Error(ErrorCode.FieldDataInvalid, Describe(keyword, label, target), string.Join('.', segments)));
                }
            }
        }

        return (values, errors.GroupBy(e => (e.FieldName, e.Description)).Select(g => g.First()).ToList());
    }

    private sealed record Missing(string Label, string Path);

    private static IEnumerable<Missing> MissingRequired(FormDefinition definition, Dictionary<string, JsonElement> values, HashSet<string> visible, string[] segments)
    {
        if (segments.Length == 0)
        {
            foreach (var f in definition.InputFields.Where(f => f.Required && !f.Hidden && visible.Contains(f.Key) && !values.ContainsKey(f.Key)))
                yield return new Missing(f.Label, f.Key);
            yield break;
        }
        var repeater = definition.InputFields.FirstOrDefault(f => f.Key == segments[0] && f.Type == "repeater");
        if (repeater is null || segments.Length < 2 || !values.TryGetValue(repeater.Key, out var rows) || rows.ValueKind != JsonValueKind.Array)
            yield break;
        var index = int.Parse(segments[1], CultureInfo.InvariantCulture);
        if (index >= rows.GetArrayLength())
            yield break;
        var row = rows[index];
        foreach (var c in (repeater.Columns ?? []).Where(c => c.Required && FormFieldTypes.IsInput(c.Type)))
            if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty(c.Key, out var cell) || cell.ValueKind == JsonValueKind.Null)
                yield return new Missing($"{repeater.Label} — dòng {index + 1}, {c.Label}", $"{repeater.Key}.{index}.{c.Key}");
    }

    private static string Describe(string keyword, string label, FormField? field) => keyword switch
    {
        "type" => $"{label}: sai kiểu dữ liệu.",
        "minimum" => $"{label} tối thiểu {field?.Min?.ToString(CultureInfo.InvariantCulture) ?? (field?.Type == "rating" ? "0" : "")}.",
        "maximum" => $"{label} tối đa {field?.Max?.ToString(CultureInfo.InvariantCulture) ?? (field?.Type == "rating" ? "5" : "")}.",
        "minLength" => $"{label} cần ít nhất {field?.MinLength} ký tự.",
        "maxLength" => $"{label} tối đa {field?.MaxLength ?? 255} ký tự.",
        "pattern" => field?.Type switch
        {
            "email" when field.Pattern is null => $"{label}: email không hợp lệ.",
            "phone" when field.Pattern is null => $"{label}: số điện thoại không hợp lệ.",
            "url" when field.Pattern is null => $"{label}: liên kết phải bắt đầu bằng http:// hoặc https://.",
            "date" or "date_range" => $"{label}: ngày theo dạng YYYY-MM-DD.",
            "datetime" => $"{label}: ngày giờ không hợp lệ.",
            "user" or "sub_tenant" => $"{label}: giá trị không hợp lệ.",
            _ => $"{label}: không đúng định dạng.",
        },
        "enum" or "const" => $"{label}: giá trị không nằm trong danh sách lựa chọn.",
        "uniqueItems" => $"{label}: có lựa chọn bị trùng.",
        "minItems" => field?.Type == "repeater" ? $"{label} cần ít nhất {field.MinRows ?? 1} dòng." : $"{label} là bắt buộc.",
        "maxItems" => field?.Type switch
        {
            "repeater" => $"{label} tối đa {field.MaxRows ?? MaxRepeaterRows} dòng.",
            "file" => $"{label} tối đa {field.MaxFiles ?? 5} tệp.",
            _ => $"{label}: quá nhiều giá trị.",
        },
        "additionalProperties" => $"{label}: có cột không thuộc bảng.",
        _ => $"{label}: giá trị không hợp lệ.",
    };
}
