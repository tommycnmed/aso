using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppCore.WebApi.Infrastructure.Converters;

public class StringEnumConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
{
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var stringValue = reader.GetString();
            if (string.IsNullOrEmpty(stringValue))
            {
                throw new JsonException($"Cannot convert empty string to enum {typeToConvert.Name}");
            }

            if (Enum.TryParse<TEnum>(stringValue, ignoreCase: true, out var result))
            {
                return result;
            }

            throw new JsonException($"Unable to convert \"{stringValue}\" to enum {typeToConvert.Name}");
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            if (reader.TryGetInt32(out var intValue))
            {
                return (TEnum)Enum.ToObject(typeof(TEnum), intValue);
            }

            if (reader.TryGetInt64(out var longValue))
            {
                return (TEnum)Enum.ToObject(typeof(TEnum), longValue);
            }
        }

        throw new JsonException($"Unable to convert token type {reader.TokenType} to enum {typeToConvert.Name}");
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}

public class StringNullableEnumConverter<TEnum> : JsonConverter<TEnum?> where TEnum : struct, Enum
{
    public override TEnum? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var stringValue = reader.GetString();
            if (string.IsNullOrEmpty(stringValue))
            {
                return null;
            }

            if (Enum.TryParse<TEnum>(stringValue, ignoreCase: true, out var result))
            {
                return result;
            }

            throw new JsonException($"Unable to convert \"{stringValue}\" to enum {typeof(TEnum).Name}");
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            if (reader.TryGetInt32(out var intValue))
            {
                return (TEnum)Enum.ToObject(typeof(TEnum), intValue);
            }

            if (reader.TryGetInt64(out var longValue))
            {
                return (TEnum)Enum.ToObject(typeof(TEnum), longValue);
            }
        }

        throw new JsonException($"Unable to convert token type {reader.TokenType} to enum {typeof(TEnum).Name}");
    }

    public override void Write(Utf8JsonWriter writer, TEnum? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
        {
            writer.WriteStringValue(value.Value.ToString());
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

public class StringNullableEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        var underlyingType = Nullable.GetUnderlyingType(typeToConvert);
        return (underlyingType ?? typeToConvert).IsEnum;
    }

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var underlyingType = Nullable.GetUnderlyingType(typeToConvert);

        if (underlyingType != null)
        {
            var converterType = typeof(StringNullableEnumConverter<>).MakeGenericType(underlyingType);
            return (JsonConverter)Activator.CreateInstance(converterType)!;
        }
        else
        {
            var converterType = typeof(StringEnumConverter<>).MakeGenericType(typeToConvert);
            return (JsonConverter)Activator.CreateInstance(converterType)!;
        }
    }
}
