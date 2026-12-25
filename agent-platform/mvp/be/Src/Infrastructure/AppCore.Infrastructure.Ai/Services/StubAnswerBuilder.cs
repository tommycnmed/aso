using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using AppCore.Application.Interfaces;

namespace AppCore.Infrastructure.Ai.Services;

internal static class StubAnswerBuilder
{
    public static AiChatCompletionResult Build(AiChatCompletionRequest request)
    {
        var numbers = ExtractNumbers(request.ContextJson);
        var title = ExtractString(request.ContextJson, "title");
        var period = ExtractString(request.ContextJson, "period");
        var scope = ExtractScope(request.ContextJson);

        var sb = new StringBuilder();
        sb.AppendLine("_(Chế độ demo — chưa cấu hình AI provider, câu trả lời được dựng từ dữ liệu snapshot.)_");
        sb.AppendLine();

        sb.AppendLine("**Phát hiện**");
        if (numbers.Count > 0)
        {
            foreach (var (path, value) in numbers)
                sb.AppendLine($"• {path} = {value:0.##}");
        }
        else
        {
            sb.AppendLine("• Snapshot chưa có chỉ số dạng số để phân tích chi tiết.");
        }

        sb.AppendLine();
        sb.AppendLine("**Nguyên nhân dự kiến**");
        sb.AppendLine("• Biến động có thể đến từ nhu cầu thị trường, ngân sách quảng cáo và hiệu suất kênh bán — cần đối chiếu thêm dữ liệu vận hành trước khi kết luận.");

        sb.AppendLine();
        sb.AppendLine("**Mức ảnh hưởng**");
        var scopeText = string.IsNullOrWhiteSpace(scope) ? "phạm vi hiện tại" : $"phạm vi {scope}";
        var periodText = string.IsNullOrWhiteSpace(period) ? "kỳ hiện tại" : $"kỳ {period}";
        sb.AppendLine($"• Số liệu {periodText}, {scopeText}{(string.IsNullOrWhiteSpace(title) ? string.Empty : $", widget \"{title}\"")}.");

        sb.AppendLine();
        sb.AppendLine("**Dữ liệu dẫn chứng**");
        sb.AppendLine($"• Snapshot widget do người dùng cung cấp khi đặt câu hỏi{(request.History.Count > 0 ? $" (kèm {request.History.Count} lượt trao đổi trước)" : string.Empty)}.");

        sb.AppendLine();
        sb.AppendLine("**Đề xuất**");
        sb.AppendLine("1. Kiểm tra các chỉ số biến động mạnh nhất trong snapshot.");
        sb.AppendLine("2. Đối chiếu với ngân sách/chi phí liên quan của kỳ tương ứng.");
        sb.AppendLine("3. Theo dõi thêm 1–2 kỳ trước khi điều chỉnh kế hoạch.");

        return new AiChatCompletionResult
        {
            Content = sb.ToString().TrimEnd(),
            Model = "stub",
            PromptTokens = null,
            CompletionTokens = null,
        };
    }

    private static List<(string Path, double Value)> ExtractNumbers(string json)
    {
        var result = new List<(string, double)>();
        if (string.IsNullOrWhiteSpace(json)) return result;

        try
        {
            using var doc = JsonDocument.Parse(json);
            Walk(doc.RootElement, string.Empty, result, max: 10);
        }
        catch (JsonException)
        {
        }

        return result;
    }

    private static void Walk(JsonElement element, string path, List<(string, double)> result, int max)
    {
        if (result.Count >= max) return;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var childPath = string.IsNullOrEmpty(path) ? property.Name : $"{path}.{property.Name}";
                    Walk(property.Value, childPath, result, max);
                    if (result.Count >= max) return;
                }
                break;

            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, $"{path}[{index++}]", result, max);
                    if (result.Count >= max) return;
                }
                break;

            case JsonValueKind.Number when element.TryGetDouble(out var number):
                result.Add((path, number));
                break;
        }
    }

    private static string? ExtractString(string json, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty(propertyName, out var value)
                   && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ExtractScope(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("scope", out var scope)
                || scope.ValueKind != JsonValueKind.Object)
                return null;

            var parts = new List<string>();
            if (scope.TryGetProperty("departmentCode", out var dept) && dept.ValueKind == JsonValueKind.String)
            {
                var code = dept.GetString();
                if (!string.IsNullOrWhiteSpace(code)) parts.Add($"phòng {code}");
            }
            if (scope.TryGetProperty("subTenantId", out var subTenant) && subTenant.ValueKind == JsonValueKind.String)
            {
                var id = subTenant.GetString();
                if (!string.IsNullOrWhiteSpace(id)) parts.Add($"sub-tenant {id}");
            }

            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
