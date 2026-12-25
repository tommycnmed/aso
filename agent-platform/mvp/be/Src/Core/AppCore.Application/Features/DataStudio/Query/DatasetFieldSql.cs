using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DataStudio.Query;

public static partial class DatasetFieldSql
{
    public static string Typed(string raw, DatasetFieldInfo field, string defaultTimeZone)
    {
        var tz = field.TimeZone is { } fieldTz && SqlText.IsValidTimeZone(fieldTz) ? fieldTz : defaultTimeZone;
        return ExprTypes.FromDataType(field.DataType) switch
        {
            ExprType.Number => $"dh_try_numeric({raw}, {SqlText.Quote(Locale(field))})",
            ExprType.Boolean => $"dh_try_bool({raw})",
            ExprType.Date => $"dh_try_date({raw}, {SqlText.Quote(DateFormat(field))}, {SqlText.Quote(tz)})",
            ExprType.DateTime => $"dh_try_timestamptz({raw}, {SqlText.Quote(DateFormat(field))}, {SqlText.Quote(tz)})",
            ExprType.Json => raw,
            _ => $"dh_try_text({raw})",
        };
    }

    public static string IsValid(string raw, string typed)
        => $"({raw} IS NULL OR jsonb_typeof({raw}) = 'null' OR {typed} IS NOT NULL)";

    public static string HasValue(string raw)
        => $"({raw} IS NOT NULL AND jsonb_typeof({raw}) <> 'null' AND ({raw}) <> '\"\"'::jsonb)";

    public static string Locale(DatasetFieldInfo field)
        => field.Locale is "vi" or "en" ? field.Locale : "auto";

    public static string DateFormat(DatasetFieldInfo field)
    {
        var format = field.DateFormat;
        if (string.IsNullOrWhiteSpace(format) || format == "auto")
            return "auto";
        if (format is "epoch_s" or "epoch_ms")
            return format;
        if (!DateFormatPattern().IsMatch(format))
            throw new QueryCompileException(ErrorCode.InvalidModelDefinition,
                $"Định dạng ngày '{format}' của trường '{field.Key}' không hợp lệ.");
        return format;
    }

    public static bool IsValidDateFormat(string? format)
        => string.IsNullOrWhiteSpace(format) || format is "auto" or "epoch_s" or "epoch_ms" || DateFormatPattern().IsMatch(format);

    public static object ParseDefault(DatasetFieldInfo field)
    {
        var value = field.DefaultValue!;
        object? parsed = ExprTypes.FromDataType(field.DataType) switch
        {
            ExprType.Number => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null,
            ExprType.Boolean => bool.TryParse(value, out var b) ? b : null,
            ExprType.Date => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null,
            ExprType.DateTime => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t.ToUniversalTime() : null,
            ExprType.Text => value,
            _ => null,
        };
        return parsed ?? throw new QueryCompileException(ErrorCode.InvalidModelDefinition,
            $"Giá trị mặc định '{value}' của trường '{field.Key}' không đúng kiểu {field.DataType}.");
    }

    [GeneratedRegex("^[A-Za-z0-9 :/\\-.,T]{1,40}$")]
    private static partial Regex DateFormatPattern();
}
