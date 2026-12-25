using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Wrappers;
using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record FilterClause
{
    public string Field { get; init; } = null!;

    public string ColumnSql { get; init; } = null!;

    public ExprType Type { get; init; }

    public string Op { get; init; } = null!;

    public object?[] Values { get; init; } = [];

    public DateRange? Range { get; init; }

    public string Render(SqlParameterBag bag, string timeZone)
    {
        var col = ColumnSql;
        if (Range is not null)
        {
            object from = Type == ExprType.DateTime ? RelativeDateRanges.StartOfDayUtc(Range.From, timeZone) : Range.From;
            object to = Type == ExprType.DateTime ? RelativeDateRanges.StartOfDayUtc(Range.To, timeZone) : Range.To;
            return $"({col} >= {bag.Add(from)} AND {col} < {bag.Add(to)})";
        }

        return Op switch
        {
            FilterOperators.Eq => Values[0] is null ? $"({col} IS NULL)" : $"({col} = {bag.Add(Values[0]!)})",
            FilterOperators.Neq => Values[0] is null
                ? $"({col} IS NOT NULL)"
                : $"({col} IS NULL OR {col} <> {bag.Add(Values[0]!)})",
            FilterOperators.In => $"({col} = ANY({bag.Add(TypedArray())}))",
            FilterOperators.NotIn => $"({col} IS NULL OR NOT ({col} = ANY({bag.Add(TypedArray())})))",
            FilterOperators.Contains => $"({col}::text ILIKE {bag.Add("%" + EscapeLike((string)Values[0]!) + "%")} ESCAPE '\\')",
            FilterOperators.StartsWith => $"({col}::text ILIKE {bag.Add(EscapeLike((string)Values[0]!) + "%")} ESCAPE '\\')",
            FilterOperators.Gt => $"({col} > {bag.Add(Values[0]!)})",
            FilterOperators.Gte => $"({col} >= {bag.Add(Values[0]!)})",
            FilterOperators.Lt => $"({col} < {bag.Add(Values[0]!)})",
            FilterOperators.Lte => $"({col} <= {bag.Add(Values[0]!)})",
            FilterOperators.Between => $"({col} >= {bag.Add(Values[0]!)} AND {col} <= {bag.Add(Values[1]!)})",
            FilterOperators.IsNull => $"({col} IS NULL)",
            FilterOperators.NotNull => $"({col} IS NOT NULL)",
            _ => throw new QueryCompileException(ErrorCode.InvalidFilter, $"Toán tử lọc '{Op}' không hợp lệ."),
        };
    }

    private object TypedArray() => Type switch
    {
        ExprType.Number => Values.Select(v => (decimal)v!).ToArray(),
        ExprType.Date => Values.Select(v => (DateOnly)v!).ToArray(),
        ExprType.DateTime => Values.Select(v => (DateTimeOffset)v!).ToArray(),
        ExprType.Boolean => Values.Select(v => (bool)v!).ToArray(),
        _ => Values.Select(v => (string)v!).ToArray(),
    };

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public static FilterClause Create(string field, string columnSql, ExprType type, string? op, JsonElement? value,
        QueryExecutionContext ctx)
    {
        op = op?.Trim().ToLowerInvariant() ?? "";
        if (!FilterOperators.All.Contains(op))
            throw Invalid(field, $"toán tử '{op}' không hợp lệ.");
        if (type == ExprType.Json)
            throw Invalid(field, "không lọc được trường JSON.");

        var clause = new FilterClause { Field = field, ColumnSql = columnSql, Type = type, Op = op };
        var temporal = ExprTypes.IsTemporal(type);

        switch (op)
        {
            case FilterOperators.IsNull or FilterOperators.NotNull:
                return clause;

            case FilterOperators.Relative:
            {
                if (!temporal)
                    throw Invalid(field, "khoảng thời gian tương đối chỉ dùng cho trường ngày.");
                if (value is not { ValueKind: JsonValueKind.String } v)
                    throw Invalid(field, "cần mã khoảng thời gian, ví dụ \"last_30_days\".");
                var range = RelativeDateRanges.Resolve(v.GetString()!, ctx.Today)
                    ?? throw Invalid(field, $"khoảng thời gian '{v.GetString()}' không hợp lệ.");
                return clause with { Range = range };
            }

            case FilterOperators.Between:
            {
                var items = ArrayOf(field, value, 2, 2);
                if (temporal)
                {
                    var from = ToDate(field, items[0], ctx);
                    var to = ToDate(field, items[1], ctx);
                    if (to < from)
                        throw Invalid(field, "ngày kết thúc trước ngày bắt đầu.");
                    return clause with { Range = new DateRange(from, to.AddDays(1)) };
                }
                return clause with { Values = [Convert(field, items[0], type, ctx), Convert(field, items[1], type, ctx)] };
            }

            case FilterOperators.In or FilterOperators.NotIn:
            {
                var items = ArrayOf(field, value, 1, ctx.Limits.MaxFilterValues);
                return clause with { Values = items.Select(i => Convert(field, i, type, ctx)).ToArray() };
            }

            case FilterOperators.Contains or FilterOperators.StartsWith:
                if (value is not { ValueKind: JsonValueKind.String } s || string.IsNullOrEmpty(s.GetString()))
                    throw Invalid(field, "cần chuỗi tìm kiếm.");
                return clause with { Values = [s.GetString()] };

            case FilterOperators.Eq or FilterOperators.Neq:
                if (value is null || value.Value.ValueKind == JsonValueKind.Null)
                    return clause with { Values = [null] };
                return clause with { Values = [Convert(field, value.Value, type, ctx)] };

            default:
            {
                if (value is null || value.Value.ValueKind == JsonValueKind.Null)
                    throw Invalid(field, "cần giá trị so sánh.");
                if (type == ExprType.DateTime && IsDateOnly(value.Value))
                {
                    var day = ToDate(field, value.Value, ctx);
                    var (newOp, boundary) = op switch
                    {
                        FilterOperators.Lte => (FilterOperators.Lt, day.AddDays(1)),
                        FilterOperators.Gt => (FilterOperators.Gte, day.AddDays(1)),
                        _ => (op, day),
                    };
                    return clause with { Op = newOp, Values = [RelativeDateRanges.StartOfDayUtc(boundary, ctx.TimeZone)] };
                }
                return clause with { Values = [Convert(field, value.Value, type, ctx)] };
            }
        }
    }

    private static JsonElement[] ArrayOf(string field, JsonElement? value, int min, int max)
    {
        if (value is not { ValueKind: JsonValueKind.Array } array)
            throw Invalid(field, "cần danh sách giá trị.");
        var items = array.EnumerateArray().ToArray();
        if (items.Length < min || items.Length > max)
            throw Invalid(field, min == max ? $"cần đúng {min} giá trị." : $"cần từ {min} đến {max} giá trị.");
        if (items.Any(i => i.ValueKind == JsonValueKind.Null))
            throw Invalid(field, "danh sách không được chứa null.");
        return items;
    }

    private static bool IsDateOnly(JsonElement value)
        => value.ValueKind == JsonValueKind.String
           && DateOnly.TryParseExact(value.GetString(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];

    private static DateOnly ToDate(string field, JsonElement value, QueryExecutionContext ctx)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!;
            if (DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                return RelativeDateRanges.TodayIn(ctx.TimeZone, dto);
        }
        throw Invalid(field, $"'{value}' không phải ngày hợp lệ (yyyy-MM-dd).");
    }

    public static object Convert(string field, JsonElement value, ExprType type, QueryExecutionContext ctx)
    {
        switch (type)
        {
            case ExprType.Number:
                if (value.ValueKind == JsonValueKind.Number)
                    return value.GetDecimal();
                if (value.ValueKind == JsonValueKind.String
                    && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                    return number;
                break;
            case ExprType.Text:
                return value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString()!,
                    JsonValueKind.Number => value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => throw Invalid(field, "cần giá trị văn bản."),
                };
            case ExprType.Boolean:
                if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    return value.GetBoolean();
                if (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var flag))
                    return flag;
                break;
            case ExprType.Date:
                return ToDate(field, value, ctx);
            case ExprType.DateTime:
                if (IsDateOnly(value))
                    return RelativeDateRanges.StartOfDayUtc(ToDate(field, value, ctx), ctx.TimeZone);
                if (value.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    return dto.ToUniversalTime();
                break;
        }
        throw Invalid(field, $"giá trị {value} không đúng kiểu {ExprTypes.DisplayName(type)}.");
    }

    private static QueryCompileException Invalid(string field, string message)
        => new(ErrorCode.InvalidFilter, $"Bộ lọc '{field}': {message}");
}
