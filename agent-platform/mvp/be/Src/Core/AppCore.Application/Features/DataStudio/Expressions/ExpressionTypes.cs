using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DataStudio.Expressions;

public enum ExprType
{
    Null,
    Number,
    Text,
    Boolean,
    Date,
    DateTime,
    Json,
}

public enum ExpressionContext
{
    Row,

    Aggregate,
}

public sealed record ResolvedField(string Sql, ExprType Type);

public interface IFieldResolver
{
    ResolvedField? Resolve(string name);
}

public sealed record CompiledExpression(string Sql, ExprType Type, bool IsAggregate);

public sealed record ExpressionCompilerOptions
{
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";
}

public sealed class SqlParameterBag
{
    private readonly List<KeyValuePair<string, object>> _items = [];

    public IReadOnlyList<KeyValuePair<string, object>> Items => _items;

    public string Add(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var name = $"@p{_items.Count}";
        _items.Add(new KeyValuePair<string, object>(name, value));
        return name;
    }
}

public static partial class SqlText
{
    public static string Quote(string value)
    {
        if (value.Contains('\0'))
            throw new ArgumentException("Giá trị chứa ký tự NUL.", nameof(value));
        return "'" + value.Replace("'", "''") + "'";
    }

    public static bool IsValidIdentifier(string name) => !string.IsNullOrEmpty(name) && SafeIdentifier().IsMatch(name);

    public static string Identifier(string name)
    {
        if (!SafeIdentifier().IsMatch(name))
            throw new ArgumentException($"Định danh không hợp lệ: {name}", nameof(name));
        return "\"" + name + "\"";
    }

    public static bool IsValidTimeZone(string tz) => TimeZoneName().IsMatch(tz);

    [GeneratedRegex("^[a-z_][a-z0-9_]{0,62}$")]
    private static partial Regex SafeIdentifier();

    [GeneratedRegex("^(UTC|[A-Za-z]+(/[A-Za-z0-9_+\\-]+){1,2})$")]
    private static partial Regex TimeZoneName();
}

public static class ExprTypes
{
    public static ExprType FromDataType(string? dataType) => dataType switch
    {
        DataTypes.Integer or DataTypes.Decimal or DataTypes.Money or DataTypes.Percent => ExprType.Number,
        DataTypes.Boolean => ExprType.Boolean,
        DataTypes.Date => ExprType.Date,
        DataTypes.DateTime => ExprType.DateTime,
        DataTypes.Json or DataTypes.Array => ExprType.Json,
        _ => ExprType.Text,
    };

    public static string ToDataType(ExprType type) => type switch
    {
        ExprType.Number => DataTypes.Decimal,
        ExprType.Boolean => DataTypes.Boolean,
        ExprType.Date => DataTypes.Date,
        ExprType.DateTime => DataTypes.DateTime,
        ExprType.Json => DataTypes.Json,
        _ => DataTypes.Text,
    };

    public static string DisplayName(ExprType type) => type switch
    {
        ExprType.Number => "Số",
        ExprType.Text => "Văn bản",
        ExprType.Boolean => "Đúng/Sai",
        ExprType.Date => "Ngày",
        ExprType.DateTime => "Ngày giờ",
        ExprType.Json => "JSON",
        _ => "NULL",
    };

    public static bool IsTemporal(ExprType type) => type is ExprType.Date or ExprType.DateTime;
}
