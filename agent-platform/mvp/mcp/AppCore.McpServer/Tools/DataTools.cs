using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AppCore.McpServer.Tools;

[McpServerToolType]
public sealed class DataTools(BackendClient backend)
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = false };

    [McpServerTool(Name = "whoami", ReadOnly = true, Idempotent = true)]
    [Description("Cho biết người dùng hiện tại là ai: tên, email, công ty con, các phòng ban và vai trò. " +
        "Gọi đầu tiên để biết phạm vi dữ liệu mà người dùng được xem.")]
    public async Task<string> WhoAmI(CancellationToken ct)
        => Serialize(await backend.GetAsync("/api/mcp/me", ct));

    [McpServerTool(Name = "search_catalog", ReadOnly = true, Idempotent = true)]
    [Description("Tìm các mô hình dữ liệu (model) và chỉ số (metric) mà người dùng được phép đọc. " +
        "Tìm theo tên, mã hoặc mô tả, ví dụ 'doanh thu', 'đơn hàng'. Bỏ trống để liệt kê tất cả (tối đa 30 model). " +
        "Kết quả trả id của model để dùng cho describe_model và run_query.")]
    public async Task<string> SearchCatalog(
        [Description("Từ khoá tìm kiếm, có thể bỏ trống.")] string? query = null,
        CancellationToken ct = default)
    {
        var path = string.IsNullOrWhiteSpace(query) ? "/api/mcp/catalog" : $"/api/mcp/catalog?q={Uri.EscapeDataString(query.Trim())}";
        return Serialize(await backend.GetAsync(path, ct));
    }

    [McpServerTool(Name = "describe_model", ReadOnly = true, Idempotent = true)]
    [Description("Mô tả một model: danh sách cột (key, nhãn, kiểu dữ liệu, vai trò dimension/measure/time) " +
        "và các chỉ số (metric) dùng được. Phải gọi trước run_query để biết đúng key cột.")]
    public async Task<string> DescribeModel(
        [Description("Id (GUID) của model, lấy từ search_catalog.")] string modelId,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(modelId, out var id))
            throw new McpException("modelId phải là GUID lấy từ search_catalog.");
        return Serialize(await backend.GetAsync($"/api/mcp/models/{id}", ct));
    }

    [McpServerTool(Name = "run_query", ReadOnly = true, Idempotent = true)]
    [Description("""
        Chạy truy vấn có cấu trúc (Query Spec, JSON) trên một model và trả về bảng kết quả (columns + rows).
        Không phải SQL. Dữ liệu tự được giới hạn theo công ty con / phòng ban của người dùng; trường cá nhân (PII) bị che;
        tối đa 1000 dòng (mặc định 200).

        Query Spec (mọi key cột lấy từ describe_model):
        {
          "mode": "aggregate" | "rows",                      // bỏ trống: aggregate nếu có measures, ngược lại rows
          "dimensions": [{ "field": "order_date", "grain": "day|week|month|quarter|year" }],
          "breakdown": { "field": "channel", "top": 5, "othersLabel": "Khác" },
          "measures": [{ "field": "amount", "agg": "sum|avg|min|max|count|count_distinct", "key": "revenue" }]
                      hoặc [{ "metric": "<mã metric>" }],
          "filters": [{ "field": "order_date", "op": "relative", "value": "this_month" }],
          "sort": [{ "field": "revenue", "dir": "desc" }],
          "limit": 100,
          "comparison": { "type": "previous_period", "timeField": "order_date" }
        }
        Toán tử filters.op: eq, neq, in, not_in, contains, starts_with, gt, gte, lt, lte, between, is_null, not_null, relative.
        Với op=in/not_in/between, value là mảng. Với op=relative, value là một trong:
        today, yesterday, last_7_days, last_14_days, last_30_days, last_90_days, last_365_days, this_week, last_week, wtd,
        this_month, last_month, mtd, last_3_months, last_6_months, this_quarter, last_quarter, qtd, this_year, last_year, ytd.
        comparison.previous_period so với kỳ liền trước cùng độ dài của bộ lọc thời gian đầu tiên (cần filter thời gian).
        Ví dụ doanh thu tháng này so với tháng trước:
        {"measures":[{"metric":"revenue"}],"filters":[{"field":"order_date","op":"relative","value":"this_month"}],
         "comparison":{"type":"previous_period","timeField":"order_date"}}
        """)]
    public async Task<string> RunQuery(
        [Description("Id (GUID) của model, lấy từ search_catalog.")] string modelId,
        [Description("Query Spec dạng đối tượng JSON, theo mô tả của công cụ.")] JsonElement spec,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(modelId, out var id))
            throw new McpException("modelId phải là GUID lấy từ search_catalog.");
        if (spec.ValueKind != JsonValueKind.Object)
            throw new McpException("spec phải là một đối tượng JSON.");

        var body = JsonNode.Parse(spec.GetRawText()) ?? throw new McpException("spec không hợp lệ.");
        return Serialize(await backend.PostAsync($"/api/mcp/models/{id}/query", body, ct));
    }

    private static string Serialize(JsonNode node) => node.ToJsonString(Pretty);
}
