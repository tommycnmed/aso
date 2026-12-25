using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AppCore.McpServer.Tools;

public sealed class FrontendOptions
{
    public const string Section = "Frontend";

    public string BaseUrl { get; set; } = "";
}

[McpServerToolType]
public sealed class DashboardTools(BackendClient backend, IOptions<FrontendOptions> frontend)
{
    [McpServerTool(Name = "build_dashboard", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("""
        Dựng và xuất bản một dashboard động rồi trả về đường link để người dùng mở. Mỗi lần gọi tạo một dashboard MỚI.
        CHỈ gọi sau khi đã chạy thử từng truy vấn bằng run_query và biết kết quả; không đưa vào dashboard khối nào chưa chạy thử.

        spec là đối tượng JSON:
        {
          "title": "Doanh thu tháng này so với tháng trước",
          "description": "tuỳ chọn",
          "items": [
            { "type": "kpi",  "title": "Tổng doanh thu", "modelId": "<GUID>", "query": <Query Spec>, "width": "quarter" },
            { "type": "line", "title": "Doanh thu theo ngày", "modelId": "<GUID>", "query": <Query Spec> },
            { "type": "insight", "text": "Nhận định dựa trên số liệu đã truy vấn, viết bằng văn bản thuần." }
          ]
        }
        type: kpi | line | area | bar | pie | table | insight. Tối đa 12 khối.
        - kpi: 1 measure (có thể thêm 1 measure mục tiêu), tuỳ chọn 1 dimension thời gian; dùng "comparison" để so với kỳ trước.
        - line / area: đúng 1 dimension thời gian (có grain), >= 1 measure.
        - bar: đúng 1 dimension, >= 1 measure (có thể thêm breakdown khi chỉ có 1 measure).
        - pie: đúng 1 dimension và 1 measure.
        - table: mode = "rows", >= 1 dimension (cột hiển thị), không có measure.
        - insight: chỉ có "text", KHÔNG hỗ trợ HTML (mọi thẻ bị hiển thị như chữ thường). Không cần modelId/query.
        width (tuỳ chọn): quarter | third | half | full; bỏ trống thì hệ thống tự xếp bố cục.
        "query" dùng đúng định dạng Query Spec của run_query, với key cột lấy từ describe_model.
        Nếu spec sai, kết quả trả về lỗi chỉ rõ khối nào (items[i]); hãy sửa spec rồi gọi lại, không tạo dashboard dở dang.
        """)]
    public async Task<string> BuildDashboard(
        [Description("Spec của dashboard dạng đối tượng JSON, theo mô tả của công cụ.")] JsonElement spec,
        CancellationToken ct = default)
    {
        if (spec.ValueKind != JsonValueKind.Object)
            throw new McpException("spec phải là một đối tượng JSON.");

        var body = JsonNode.Parse(spec.GetRawText()) ?? throw new McpException("spec không hợp lệ.");
        var data = (await backend.PostAsync("/api/mcp/dashboards", body, ct)).AsObject();

        var slug = data["slug"]?.GetValue<string>();
        var appCode = data["appCode"]?.GetValue<string>();
        data["url"] = LinkTo(slug, appCode);
        return data.ToJsonString();
    }

    [McpServerTool(Name = "list_my_dashboards", ReadOnly = true, Idempotent = true)]
    [Description("Liệt kê các dashboard AI đã dựng cho người dùng hiện tại (mới nhất trước), kèm đường link.")]
    public async Task<string> ListMyDashboards(CancellationToken ct = default)
    {
        var data = await backend.GetAsync("/api/mcp/dashboards", ct);
        if (data is JsonArray list)
            foreach (var item in list.OfType<JsonObject>())
                item["url"] = LinkTo(item["slug"]?.GetValue<string>(), item["appCode"]?.GetValue<string>());
        return data.ToJsonString();
    }

    private string? LinkTo(string? slug, string? appCode)
    {
        var baseUrl = frontend.Value.BaseUrl.TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(slug))
            return null;
        var url = $"{baseUrl}/d/{Uri.EscapeDataString(slug)}";
        return string.IsNullOrEmpty(appCode) ? url : $"{url}?app={Uri.EscapeDataString(appCode)}";
    }
}
