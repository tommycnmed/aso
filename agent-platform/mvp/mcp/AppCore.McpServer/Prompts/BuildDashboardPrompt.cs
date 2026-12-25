using System.ComponentModel;
using ModelContextProtocol.Server;

namespace AppCore.McpServer.Prompts;

[McpServerPromptType]
public sealed class BuildDashboardPrompt
{
    [McpServerPrompt(Name = "build-dashboard", Title = "Dựng dashboard")]
    [Description("Dựng dashboard từ dữ liệu công ty theo yêu cầu bằng lời, kèm nhận định, rồi trả link.")]
    public static string BuildDashboard(
        [Description("Yêu cầu, ví dụ: tổng doanh thu tháng này so với tháng trước kèm nhận định")] string request)
        => $$"""
            Hãy dựng một dashboard theo yêu cầu sau của người dùng:

            "{{request}}"

            Làm lần lượt, không bỏ bước:
            1. Gọi whoami để biết người dùng thuộc công ty con / phòng ban nào (chỉ để hiểu phạm vi dữ liệu).
            2. Gọi search_catalog với từ khoá của yêu cầu để tìm model và chỉ số phù hợp. Nếu không có dữ liệu phù hợp,
               nói rõ cho người dùng biết và dừng; không tự bịa số liệu.
            3. Gọi describe_model cho model đã chọn để lấy đúng key cột. Không đoán key.
            4. Lên kế hoạch ngắn gọn (3-6 khối): thường là KPI có so sánh kỳ trước, biểu đồ xu hướng theo thời gian,
               biểu đồ phân rã theo một chiều quan trọng, và một khối nhận định. Nói kế hoạch cho người dùng trước khi dựng.
            5. Chạy thử TỪNG truy vấn bằng run_query và đọc kết quả. Dùng kết quả này để viết nhận định.
               Nếu truy vấn lỗi hoặc rỗng, sửa truy vấn hoặc bỏ khối đó.
            6. Viết nhận định (khối insight) chỉ dựa trên số liệu vừa truy vấn: nêu con số, % thay đổi, khoảng thời gian,
               nguyên nhân có thể thấy được từ dữ liệu. Nếu dữ liệu không đủ để kết luận thì nói là chưa đủ. Văn bản thuần, không HTML.
            7. Gọi build_dashboard một lần với các khối đã chạy thử. Nếu báo lỗi ở items[i], sửa đúng khối đó rồi gọi lại.
            8. Trả lời người dùng: đường link dashboard (trường url), danh sách các khối đã dựng, và tóm tắt 2-3 ý chính của nhận định.
               Nhắc rằng dashboard chỉ mình họ xem được và muốn chia sẻ thì nhờ quản trị viên.
            """;
}
