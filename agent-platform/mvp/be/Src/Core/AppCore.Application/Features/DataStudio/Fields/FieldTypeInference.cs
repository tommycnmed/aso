using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DataStudio.Fields;

public sealed record InferredField
{
    public string Key { get; init; } = null!;

    public string JsonPath { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string DataType { get; init; } = null!;

    public string? DisplayType { get; init; }

    public string? Locale { get; init; }

    public string? DateFormat { get; init; }

    public int SampleCount { get; init; }

    public int NonNullCount { get; init; }

    public int DistinctCount { get; init; }

    public decimal ValidRatio { get; init; }

    public List<string> Samples { get; init; } = [];

    public List<string>? EnumValues { get; init; }
}

public static partial class FieldTypeInference
{
    private const decimal Threshold = 95m;
    private const int MaxEnumValues = 50;
    private const int MaxDepth = 2;

    private static readonly HashSet<string> TrueWords = ["true", "t", "yes", "y", "có", "co", "x", "✓", "checked", "on"];
    private static readonly HashSet<string> FalseWords = ["false", "f", "no", "n", "không", "khong", "off", "unchecked"];
    private static readonly string[] DateHints =
        ["date", "time", "_at", "day", "ngày", "ngay", "thời gian", "thoi_gian", "deadline", "hạn", "han_", "created", "updated", "modified"];

    public static List<InferredField> Infer(IEnumerable<IReadOnlyDictionary<string, object?>> payloads)
    {
        var rows = payloads.Select(p => JsonSerializer.SerializeToElement(p)).ToList();
        var columns = new Dictionary<string, (List<string> Path, List<JsonElement> Values)>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var row in rows)
            Collect(row, [], columns, order, 0);

        var usedKeys = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<InferredField>();
        foreach (var name in order)
        {
            var (path, values) = columns[name];
            var field = InferColumn(path, values, rows.Count);
            result.Add(field with { Key = UniqueKey(Slug(string.Join("_", path)), usedKeys) });
        }
        return result;
    }

    private static void Collect(JsonElement element, List<string> path,
        Dictionary<string, (List<string> Path, List<JsonElement> Values)> columns, List<string> order, int depth)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;
        foreach (var property in element.EnumerateObject())
        {
            var current = new List<string>(path) { property.Name };
            var value = property.Value;
            if (value.ValueKind == JsonValueKind.Object && depth + 1 < MaxDepth && !IsLarkValueObject(value))
            {
                Collect(value, current, columns, order, depth + 1);
                continue;
            }
            var name = string.Join("\u001f", current);
            if (!columns.TryGetValue(name, out var column))
            {
                column = (current, []);
                columns[name] = column;
                order.Add(name);
            }
            column.Values.Add(value);
        }
    }

    private static InferredField InferColumn(List<string> path, List<JsonElement> all, int sampleCount)
    {
        var values = all.Where(HasValue).ToList();
        var label = path[^1];
        var jsonPath = ToJsonPath(path);
        var texts = values.Select(TextOf).ToList();
        var distinct = texts.Distinct(StringComparer.Ordinal).ToList();

        InferredField Make(string dataType, string? displayType, int valid, string? locale = null, string? dateFormat = null,
            List<string>? enumValues = null) => new()
        {
            Key = "",
            JsonPath = jsonPath,
            Label = label,
            DataType = dataType,
            DisplayType = displayType,
            Locale = locale,
            DateFormat = dateFormat,
            SampleCount = sampleCount,
            NonNullCount = values.Count,
            DistinctCount = distinct.Count,
            ValidRatio = values.Count == 0 ? 100m : Math.Round(valid * 100m / values.Count, 2),
            Samples = distinct.Take(5).ToList(),
            EnumValues = enumValues,
        };

        if (values.Count == 0)
            return Make(DataTypes.Text, null, 0);

        if (values.All(v => v.ValueKind is JsonValueKind.Array or JsonValueKind.Object))
        {
            if (values.All(IsPersonValue))
                return Make(DataTypes.Text, DisplayTypes.Person, values.Count);
            if (values.All(IsUrlValue))
                return Make(DataTypes.Text, DisplayTypes.Url, values.Count);
            if (values.All(IsAttachmentValue))
                return Make(DataTypes.Json, DisplayTypes.Attachment, values.Count);
            if (values.All(v => v.ValueKind == JsonValueKind.Array && v.EnumerateArray().All(e => e.ValueKind == JsonValueKind.String)))
                return Make(DataTypes.Text, DisplayTypes.MultiOption, values.Count);
            return Make(values.All(v => v.ValueKind == JsonValueKind.Array) ? DataTypes.Array : DataTypes.Json, null, values.Count);
        }

        var bools = values.Count(v => v.ValueKind is JsonValueKind.True or JsonValueKind.False
                                      || (v.ValueKind == JsonValueKind.String && IsBoolWord(v.GetString()!)));
        if (Ratio(bools, values.Count) >= Threshold && values.Any(v => v.ValueKind is JsonValueKind.True or JsonValueKind.False || IsStrictBoolWord(v)))
            return Make(DataTypes.Boolean, DisplayTypes.Checkbox, bools);

        var nameHintsDate = DateHints.Any(h => string.Join(" ", path).Contains(h, StringComparison.OrdinalIgnoreCase));
        var dateInfo = values.Select(v => ParseDate(v, nameHintsDate)).ToList();
        var dateOk = dateInfo.Count(d => d.Ok);
        if (Ratio(dateOk, values.Count) >= Threshold)
        {
            var hasTime = dateInfo.Any(d => d.Ok && d.HasTime);
            var epoch = dateInfo.Where(d => d.Ok).Select(d => d.Format).Distinct().ToList();
            var format = epoch.Count == 1 && epoch[0] is "epoch_s" or "epoch_ms" ? epoch[0] : "auto";
            return Make(hasTime ? DataTypes.DateTime : DataTypes.Date, null, dateOk, dateFormat: format);
        }

        var numbers = values.Select(ParseNumber).ToList();
        var numberOk = numbers.Count(n => n.Ok);
        if (Ratio(numberOk, values.Count) >= Threshold)
        {
            var percent = numbers.Count(n => n.Percent) * 2 >= numberOk;
            var currency = numbers.Count(n => n.Currency) * 2 >= numberOk;
            var integer = numbers.Where(n => n.Ok).All(n => n.Value == decimal.Truncate(n.Value));
            var locale = numbers.Any(n => n.Locale == "vi") ? "vi" : numbers.Any(n => n.Locale == "en") ? "en" : null;
            var (dataType, display) = percent ? (DataTypes.Percent, DisplayTypes.Percent)
                : currency ? (DataTypes.Money, DisplayTypes.Currency)
                : integer ? (DataTypes.Integer, (string?)null)
                : (DataTypes.Decimal, (string?)null);
            return Make(dataType, display, numberOk, locale: locale);
        }

        if (distinct.Count <= MaxEnumValues && values.Count >= 20 && distinct.Count * 20 <= values.Count)
            return Make(DataTypes.Enum, DisplayTypes.Option, values.Count, enumValues: distinct.OrderBy(x => x, StringComparer.Ordinal).ToList());

        if (texts.All(t => t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            return Make(DataTypes.Text, DisplayTypes.Url, values.Count);
        if (texts.All(t => EmailPattern().IsMatch(t)))
            return Make(DataTypes.Text, DisplayTypes.Email, values.Count);

        return Make(DataTypes.Text, null, values.Count);
    }

    private static bool HasValue(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => false,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(v.GetString()),
        JsonValueKind.Array => v.GetArrayLength() > 0,
        _ => true,
    };

    private static string TextOf(JsonElement v) => v.ValueKind == JsonValueKind.String ? v.GetString()! : v.GetRawText();

    private static bool IsLarkValueObject(JsonElement v)
        => v.TryGetProperty("link", out _) || (v.TryGetProperty("text", out _) && v.EnumerateObject().Count() <= 3)
           || (v.TryGetProperty("id", out _) && v.TryGetProperty("name", out _));

    private static bool IsPersonValue(JsonElement v)
    {
        static bool Person(JsonElement e) => e.ValueKind == JsonValueKind.Object
                                             && e.TryGetProperty("name", out _)
                                             && (e.TryGetProperty("id", out _) || e.TryGetProperty("en_name", out _) || e.TryGetProperty("email", out _));
        return v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().All(Person) : Person(v);
    }

    private static bool IsUrlValue(JsonElement v)
        => v.ValueKind == JsonValueKind.Object && v.TryGetProperty("link", out _);

    private static bool IsAttachmentValue(JsonElement v)
        => v.ValueKind == JsonValueKind.Array && v.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object
            && (e.TryGetProperty("file_token", out _) || e.TryGetProperty("url", out _) || e.TryGetProperty("tmp_url", out _)));

    private static bool IsBoolWord(string s)
    {
        var w = s.Trim().ToLowerInvariant();
        return TrueWords.Contains(w) || FalseWords.Contains(w);
    }

    private static bool IsStrictBoolWord(JsonElement v)
        => v.ValueKind == JsonValueKind.String
           && v.GetString()!.Trim().ToLowerInvariant() is "true" or "false" or "yes" or "no" or "có" or "không" or "co" or "khong";

    private readonly record struct NumberInfo(bool Ok, decimal Value, bool Percent, bool Currency, string? Locale);

    private static NumberInfo ParseNumber(JsonElement v)
    {
        if (v.ValueKind == JsonValueKind.Number)
            return v.TryGetDecimal(out var d) ? new NumberInfo(true, d, false, false, null) : default;
        if (v.ValueKind != JsonValueKind.String)
            return default;

        var s = v.GetString()!.Trim();
        var percent = s.EndsWith('%');
        var currency = CurrencyPattern().IsMatch(s);
        var core = NumberDecorations().Replace(s, "");
        if (core.Length == 0 || !core.Any(char.IsDigit) || NonNumeric().IsMatch(core))
            return default;
        if (s.StartsWith('(') && s.EndsWith(')'))
            core = "-" + core;

        string? locale = null;
        string normalized;
        var lastDot = core.LastIndexOf('.');
        var lastComma = core.LastIndexOf(',');
        if (lastDot >= 0 && lastComma >= 0)
        {
            locale = lastComma > lastDot ? "vi" : "en";
            normalized = locale == "vi" ? core.Replace(".", "").Replace(',', '.') : core.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            if (ThousandsComma().IsMatch(core)) { normalized = core.Replace(",", ""); locale = "en"; }
            else { normalized = core.Replace(',', '.'); locale = "vi"; }
        }
        else if (ThousandsDots().IsMatch(core))
        {
            normalized = core.Replace(".", "");
            locale = "vi";
        }
        else
        {
            normalized = core;
        }

        return decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value)
            ? new NumberInfo(true, value, percent, currency, locale)
            : default;
    }

    private readonly record struct DateInfo(bool Ok, bool HasTime, string Format);

    private static readonly string[] DateOnlyFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "yyyy/MM/dd"];
    private static readonly string[] DateTimeFormats =
        ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "d/M/yyyy H:mm", "yyyy/MM/dd HH:mm"];

    private static DateInfo ParseDate(JsonElement v, bool nameHintsDate)
    {
        if (v.ValueKind == JsonValueKind.Number || (v.ValueKind == JsonValueKind.String && EpochPattern().IsMatch(v.GetString()!)))
        {
            if (!nameHintsDate || !decimal.TryParse(TextOf(v), NumberStyles.Number, CultureInfo.InvariantCulture, out var n))
                return default;
            if (n is >= 946_684_800_000 and <= 4_102_444_800_000)
                return new DateInfo(true, true, "epoch_ms");
            if (n is >= 946_684_800 and <= 4_102_444_800)
                return new DateInfo(true, true, "epoch_s");
            return default;
        }
        if (v.ValueKind != JsonValueKind.String)
            return default;

        var s = v.GetString()!.Trim();
        if (DateOnly.TryParseExact(s, DateOnlyFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return new DateInfo(true, false, "auto");
        if (DateTime.TryParseExact(s, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return new DateInfo(true, true, "auto");
        if (IsoDateTime().IsMatch(s) && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
            return new DateInfo(true, true, "auto");
        return default;
    }

    private static decimal Ratio(int part, int total) => total == 0 ? 0 : part * 100m / total;

    private static string ToJsonPath(List<string> path)
        => "$" + string.Concat(path.Select(p => SimpleKey().IsMatch(p) ? "." + p : $"['{p}']"));

    public static string Slug(string name)
    {
        var normalized = name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : '_');
        }
        var slug = MultiUnderscore().Replace(sb.ToString(), "_").Trim('_');
        if (slug.Length == 0)
            slug = "field";
        if (!char.IsLetter(slug[0]))
            slug = "f_" + slug;
        return slug.Length > 90 ? slug[..90] : slug;
    }

    private static string UniqueKey(string key, HashSet<string> used)
    {
        var candidate = key;
        for (var i = 2; !used.Add(candidate); i++)
            candidate = $"{key}_{i}";
        return candidate;
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex SimpleKey();

    [GeneratedRegex("_+")]
    private static partial Regex MultiUnderscore();

    [GeneratedRegex("[^0-9.,\\-]")]
    private static partial Regex NonNumeric();

    [GeneratedRegex("(₫|vnđ|vnd|đ|\\$|usd|%|\\s|\\(|\\))", RegexOptions.IgnoreCase)]
    private static partial Regex NumberDecorations();

    [GeneratedRegex("^-?\\d{1,3}(,\\d{3})+$")]
    private static partial Regex ThousandsComma();

    [GeneratedRegex("^-?\\d{1,3}(\\.\\d{3}){2,}$")]
    private static partial Regex ThousandsDots();

    [GeneratedRegex("(₫|đ|vnd|vnđ|\\$|usd)", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencyPattern();

    [GeneratedRegex("^\\d{10,13}$")]
    private static partial Regex EpochPattern();

    [GeneratedRegex("^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}")]
    private static partial Regex IsoDateTime();

    [GeneratedRegex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$")]
    private static partial Regex EmailPattern();
}
