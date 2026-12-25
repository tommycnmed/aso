using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record AiCommentaryContent
{
    public string Headline { get; init; } = "";
    public List<string> Highlights { get; init; } = [];
    public List<string> Risks { get; init; } = [];
    public List<AiCommentaryImprovement> Improvements { get; init; } = [];
    public string? FollowUp { get; init; }
    public string? Trend { get; init; }
}

public sealed record AiCommentaryImprovement
{
    public string Title { get; init; } = "";
    public string Reason { get; init; } = "";
    public string Action { get; init; } = "";
    public string Priority { get; init; } = "medium";
}

public sealed record PreviousCommentary(string PeriodKey, string Summary);

public sealed record CommentaryWidgetInfo(string Name, string WidgetType, string? Description, string? ModelName);

public static class AiCommentaryPrompt
{
    public const int MinImprovements = 2;
    public const int MaxImprovements = 4;
    public const int MaxPreviousSummaryLength = 600;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static object CurrentData(TabularResult result)
    {
        var labels = Labels(result.Columns);
        Dictionary<string, object?> ToRecord(object?[] row) => labels.Select((l, i) => (l, v: i < row.Length ? row[i] : null))
            .ToDictionary(x => x.l, x => x.v);
        var total = result.Total ?? result.Rows.Count;
        return new
        {
            columns = result.Columns.Select((c, i) => new { label = labels[i], type = c.Type, role = c.Role, format = c.Format }),
            rows = result.Rows.Take(AiCommentaryQueryBuilder.MaxCurrentRows).Select(ToRecord).ToList(),
            totalRows = total,
            truncated = total > Math.Min(result.Rows.Count, AiCommentaryQueryBuilder.MaxCurrentRows),
            previousPeriod = result.Comparison is { } c
                ? new { from = c.From, to = c.To.AddDays(-1), rows = c.Rows.Select(ToRecord).ToList() }
                : null,
        };
    }

    public static object HistoryData(TabularResult result, CommentaryPeriod period) => new
    {
        grain = period.Grain,
        from = period.HistoryFrom,
        to = period.To,
        columns = Labels(result.Columns),
        rows = result.Rows,
        truncated = result.Meta.Truncated,
    };

    public static bool IsEmpty(TabularResult result)
    {
        if (result.Rows.Count == 0)
            return true;
        var measureIndexes = result.Columns.Select((c, i) => (c, i)).Where(x => x.c.Role == "measure").Select(x => x.i).ToList();
        if (measureIndexes.Count == 0)
            return false;
        return result.Rows.All(r => measureIndexes.All(i => i >= r.Length || r[i] is null || IsZero(r[i])));
    }

    public static string BuildContextJson(CommentaryWidgetInfo widget, Guid? subTenantId, string departmentCode, CommentaryPeriod period,
        object current, object history, IReadOnlyList<PreviousCommentary> previous, string? instruction)
        => JsonSerializer.Serialize(new
        {
            widget = new { name = widget.Name, type = widget.WidgetType, description = widget.Description, model = widget.ModelName },
            scope = new { subTenantId, department = departmentCode, departmentLabel = DepartmentEnums.GetLabel(departmentCode) },
            frequency = period.Frequency,
            period = new { key = period.Key, label = period.Label, from = period.From, to = period.To },
            current,
            history,
            previousCommentaries = previous.Select(p => new { period = p.PeriodKey, summary = Truncate(p.Summary, MaxPreviousSummaryLength) }),
            instruction = string.IsNullOrWhiteSpace(instruction) ? null : instruction.Trim(),
        }, Json);

    public static string SystemPrompt(string departmentCode, CommentaryPeriod period)
    {
        var department = DepartmentEnums.GetLabel(departmentCode) ?? departmentCode;
        return $$"""
            Bạn là chuyên viên phân tích dữ liệu của phòng ban "{{department}}". Nhiệm vụ: nhận xét số liệu của một widget
            dashboard cho kỳ đã kết thúc "{{period.Label}}" và đưa ra gợi ý cải thiện, nâng cấp cho kỳ tiếp theo.

            Dữ liệu (JSON trong ngữ cảnh):
            - current: số liệu kỳ nhận xét; columns mô tả cột, rows là các dòng {nhãn cột: giá trị};
              previousPeriod (nếu có) là kỳ liền trước cùng độ dài.
            - history: chuỗi số liệu quá khứ theo grain "{{period.Grain}}" từ history.from tới history.to (gồm cả kỳ nhận xét);
              columns là nhãn cột, rows là mảng giá trị theo đúng thứ tự cột.
            - previousCommentaries: tóm tắt nhận xét các kỳ trước (mới nhất trước).
            - instruction: yêu cầu riêng của người cấu hình widget (nếu có) — ưu tiên làm theo.

            Quy tắc:
            1. Chỉ dùng số trong dữ liệu; ghi rõ số lấy từ kỳ / cột nào. Không bịa nguyên nhân — chỉ nêu giả thuyết khi dữ liệu có dấu hiệu.
            2. So sánh kỳ nhận xét với: kỳ liền trước, trung bình chuỗi lịch sử, cùng kỳ năm trước (nếu chuỗi đủ dài).
            3. truncated = true nghĩa là chỉ có một phần dữ liệu — nói rõ điều đó.
            4. BẮT BUỘC {{MinImprovements}}–{{MaxImprovements}} gợi ý cải thiện / nâng cấp, kể cả khi kết quả tốt (duy trì, mở rộng điểm mạnh).
               Mỗi gợi ý gắn với một con số hoặc xu hướng cụ thể, nêu việc phòng ban làm được và mức ưu tiên.
               Không gợi ý chung chung kiểu "cần theo dõi thêm".
            5. Nếu previousCommentaries có gợi ý → followUp đánh giá ngắn số liệu kỳ này có cải thiện theo hướng đó không; không có → null.
            6. Viết tiếng Việt, ngắn gọn, số định dạng kiểu Việt Nam (1.234.567; 12,5%).

            Chỉ trả về MỘT object JSON (không markdown, không giải thích) đúng schema:
            {"headline": string, "highlights": [string] (2-4 ý), "risks": [string] (0-3 ý),
             "improvements": [{"title": string, "reason": string, "action": string, "priority": "high"|"medium"|"low"}] ({{MinImprovements}}-{{MaxImprovements}} ý),
             "followUp": string|null, "trend": "up"|"down"|"flat"|"mixed"}
            """;
    }

    public const string Question = "Hãy nhận xét kỳ này theo đúng quy tắc và schema JSON đã nêu.";

    public static string RetryQuestion(string problem)
        => $"Câu trả lời trước không hợp lệ: {problem}. Chỉ trả về đúng một object JSON theo schema, có {MinImprovements}–{MaxImprovements} improvements.";

    public static (AiCommentaryContent? Content, string? Problem) Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return (null, "câu trả lời rỗng");
        var text = raw.Trim();
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
            return (null, "không tìm thấy object JSON");
        AiCommentaryContent? content;
        try
        {
            content = JsonSerializer.Deserialize<AiCommentaryContent>(text[start..(end + 1)], Json);
        }
        catch (JsonException ex)
        {
            return (null, $"JSON lỗi ({ex.Message})");
        }
        if (content is null || string.IsNullOrWhiteSpace(content.Headline))
            return (null, "thiếu headline");
        var improvements = content.Improvements.Where(i => !string.IsNullOrWhiteSpace(i.Title) && !string.IsNullOrWhiteSpace(i.Action)).ToList();
        if (improvements.Count < MinImprovements)
            return (null, $"cần ít nhất {MinImprovements} gợi ý cải thiện (improvements), nhận được {improvements.Count}");
        return (content with
        {
            Improvements = improvements.Take(MaxImprovements)
                .Select(i => i with { Priority = i.Priority is "high" or "medium" or "low" ? i.Priority : "medium" }).ToList(),
            Trend = content.Trend is "up" or "down" or "flat" or "mixed" ? content.Trend : null,
            FollowUp = string.IsNullOrWhiteSpace(content.FollowUp) ? null : content.FollowUp,
        }, null);
    }

    public static string ToMarkdown(AiCommentaryContent content)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"**{content.Headline}**");
        AppendList(sb, "Điểm chính", content.Highlights);
        AppendList(sb, "Rủi ro", content.Risks);
        if (content.Improvements.Count > 0)
        {
            sb.AppendLine().AppendLine("**Gợi ý cải thiện**");
            foreach (var i in content.Improvements)
                sb.AppendLine($"- [{PriorityLabel(i.Priority)}] **{i.Title}** — {i.Reason} → {i.Action}");
        }
        if (content.FollowUp is { } followUp)
            sb.AppendLine().AppendLine($"_Theo dõi gợi ý kỳ trước:_ {followUp}");
        return sb.ToString().TrimEnd();
    }

    public static string Summarize(AiCommentaryContent content)
        => Truncate($"{content.Headline} Gợi ý: {string.Join("; ", content.Improvements.Select(i => i.Title))}", MaxPreviousSummaryLength);

    private static void AppendList(StringBuilder sb, string title, List<string> items)
    {
        if (items.Count == 0)
            return;
        sb.AppendLine().AppendLine($"**{title}**");
        foreach (var item in items)
            sb.AppendLine($"- {item}");
    }

    private static string PriorityLabel(string priority) => priority switch
    {
        "high" => "Cao",
        "low" => "Thấp",
        _ => "Vừa",
    };

    private static List<string> Labels(List<TabularColumn> columns)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        return columns.Select(c =>
        {
            var label = string.IsNullOrWhiteSpace(c.Label) ? c.Key : c.Label;
            var n = seen[label] = seen.GetValueOrDefault(label) + 1;
            return n == 1 ? label : $"{label} ({n})";
        }).ToList();
    }

    private static bool IsZero(object? value) => value switch
    {
        decimal d => d == 0,
        double d => d == 0,
        float f => f == 0,
        long l => l == 0,
        int i => i == 0,
        JsonElement { ValueKind: JsonValueKind.Number } e => e.GetDecimal() == 0,
        _ => false,
    };

    public static string Truncate(string text, int max) => text.Length <= max ? text : text[..max] + "…";
}
