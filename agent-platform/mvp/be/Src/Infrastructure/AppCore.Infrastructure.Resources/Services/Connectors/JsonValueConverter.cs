using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace AppCore.Infrastructure.Resources.Services.Connectors;

internal static class JsonValueConverter
{
    public static Dictionary<string, object?> ToDictionary(JsonElement element)
    {
        var result = new Dictionary<string, object?>();
        if (element.ValueKind != JsonValueKind.Object)
            return result;

        foreach (var property in element.EnumerateObject())
            result[property.Name] = ToClr(property.Value);

        return result;
    }

    public static object? ToClr(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => ToDictionary(value),
        JsonValueKind.Array => ToList(value),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => ToNumber(value),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static List<object?> ToList(JsonElement array)
    {
        var result = new List<object?>();
        foreach (var item in array.EnumerateArray())
            result.Add(ToClr(item));
        return result;
    }

    private static object ToNumber(JsonElement number)
    {
        if (number.TryGetInt64(out var longValue))
            return longValue;
        if (number.TryGetDecimal(out var decimalValue))
            return decimalValue;
        return number.GetDouble();
    }
}

internal static class CursorValues
{
    public static string? GetString(Dictionary<string, object?>? cursor, string key)
    {
        if (cursor is null || !cursor.TryGetValue(key, out var value) || value is null)
            return null;

        return value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            JsonElement element => element.ToString(),
            _ => string.Format(CultureInfo.InvariantCulture, "{0}", value),
        };
    }

    public static int? GetInt(Dictionary<string, object?>? cursor, string key)
    {
        if (cursor is null || !cursor.TryGetValue(key, out var value) || value is null)
            return null;

        return value switch
        {
            int intValue => intValue,
            long longValue => (int)longValue,
            JsonElement { ValueKind: JsonValueKind.Number } element when element.TryGetInt32(out var parsed) => parsed,
            JsonElement { ValueKind: JsonValueKind.String } element when int.TryParse(element.GetString(), out var parsedText) => parsedText,
            _ => null,
        };
    }
}
