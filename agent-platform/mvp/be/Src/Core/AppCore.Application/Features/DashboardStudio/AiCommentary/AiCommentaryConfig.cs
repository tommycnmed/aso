using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using AppCore.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using static AppCore.Domain.Constants.AiCommentaryConstants;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record AiCommentaryConfig
{
    public bool Enabled { get; init; }

    public string Frequency { get; init; } = Frequencies.Daily;

    public int? HistoryPeriods { get; init; }

    public string? TimeField { get; init; }

    public int BreakdownTop { get; init; } = 5;

    public List<string>? Departments { get; init; }

    public string? Instruction { get; init; }

    public const string Key = "aiCommentary";
    public const int MaxInstructionLength = 500;
    public const int MaxBreakdownTop = 10;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static AiCommentaryConfig? FromInteractions(string? interactionsJson)
    {
        if (string.IsNullOrWhiteSpace(interactionsJson))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(interactionsJson);
            return FromInteractions(doc.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static AiCommentaryConfig? FromInteractions(JsonElement? interactions)
    {
        if (interactions is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty(Key, out var node) || node.ValueKind != JsonValueKind.Object)
            return null;
        try
        {
            return node.Deserialize<AiCommentaryConfig>(JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public int EffectiveHistoryPeriods => HistoryPeriods ?? AiCommentaryRules.HistoryLimits(Frequency).Default;
}

public static class AiCommentaryRules
{
    public static (int Default, int Min, int Max) HistoryLimits(string frequency) => frequency switch
    {
        Frequencies.Monthly => (12, 3, 36),
        Frequencies.Quarterly => (8, 4, 20),
        Frequencies.Yearly => (5, 2, 10),
        _ => (30, 7, 90),
    };

    public static string Grain(string frequency) => frequency switch
    {
        Frequencies.Monthly => "month",
        Frequencies.Quarterly => "quarter",
        Frequencies.Yearly => "year",
        _ => "day",
    };

    public static bool IsTemporal(string dataType) => dataType is DataTypes.Date or DataTypes.DateTime;

    public static string? ResolveTimeField(AiCommentaryConfig config, QuerySpec? spec, IReadOnlyDictionary<string, SlotFieldInfo> fields)
    {
        bool Temporal(string? key) => key is not null && fields.TryGetValue(key, out var f) && IsTemporal(f.DataType);

        if (!string.IsNullOrWhiteSpace(config.TimeField))
            return Temporal(config.TimeField) ? config.TimeField : null;
        if (spec?.Comparison?.TimeField is { } comparisonField && Temporal(comparisonField))
            return comparisonField;
        if (spec?.Filters.FirstOrDefault(f => f.Op is FilterOperators.Relative or FilterOperators.Between && Temporal(f.Field)) is { } filter)
            return filter.Field;
        if (spec?.Dimensions.FirstOrDefault(d => !string.IsNullOrEmpty(d.Grain) && Temporal(d.Field)) is { } dimension)
            return dimension.Field;
        return fields.Values.FirstOrDefault(f => f.Role == FieldRoles.Time && IsTemporal(f.DataType))?.Key;
    }

    public static string? Validate(AiCommentaryConfig? config, string widgetType, Guid? modelId, QuerySpec? spec,
        IReadOnlyDictionary<string, SlotFieldInfo> fields)
    {
        if (config is null || !config.Enabled)
            return null;
        if (modelId is null || widgetType is WidgetTypes.Html or WidgetTypes.Text)
            return "Widget không có dữ liệu, không bật được nhận xét AI.";
        if (!Frequencies.All.Contains(config.Frequency ?? ""))
            return "Tần suất nhận xét không hợp lệ (ngày / tháng / quý / năm).";
        if (ResolveTimeField(config, spec, fields) is null)
            return string.IsNullOrWhiteSpace(config.TimeField)
                ? "Cần chọn trường thời gian để AI so sánh với quá khứ."
                : $"Trường thời gian '{config.TimeField}' không tồn tại hoặc không phải kiểu ngày.";
        var (_, min, max) = HistoryLimits(config.Frequency!);
        if (config.HistoryPeriods is { } periods && (periods < min || periods > max))
            return $"Số kỳ lịch sử phải từ {min} đến {max}.";
        if (config.BreakdownTop < 0 || config.BreakdownTop > AiCommentaryConfig.MaxBreakdownTop)
            return $"Top nhóm trong lịch sử phải từ 0 đến {AiCommentaryConfig.MaxBreakdownTop}.";
        if (config.Departments?.FirstOrDefault(d => !DepartmentEnums.IsValid(d)) is { } invalid)
            return $"Phòng ban không hợp lệ: {invalid}.";
        if (config.Instruction is { Length: > AiCommentaryConfig.MaxInstructionLength })
            return $"Hướng dẫn cho AI tối đa {AiCommentaryConfig.MaxInstructionLength} ký tự.";
        return null;
    }
}
