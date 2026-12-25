using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AppCore.McpServer.Tools;

[McpServerToolType]
public sealed class SkillTools(BackendClient backend)
{
    [McpServerTool(Name = "list_my_skills", ReadOnly = true, Idempotent = true)]
    [Description("""
        Liệt kê các skill (quy trình làm việc chuẩn) mà công ty / phòng ban đã giao cho người dùng này, kèm mô tả khi nào dùng.
        Gọi ở đầu mỗi công việc mới của người dùng (báo cáo, phân tích, soạn nội dung nghiệp vụ...). Nếu có skill phù hợp với
        yêu cầu, gọi get_skill rồi làm theo hướng dẫn trong đó thay vì tự nghĩ quy trình.
        """)]
    public async Task<string> ListMySkills(CancellationToken ct = default)
        => (await backend.GetAsync("/api/skills/mine", ct)).ToJsonString();

    [McpServerTool(Name = "get_skill", ReadOnly = true, Idempotent = true)]
    [Description("""
        Lấy nội dung đầy đủ của một skill (SKILL.md) đã áp tuỳ biến theo công ty / phòng ban của người dùng, kèm danh sách file
        tham chiếu. Làm theo hướng dẫn trong skill. Chỉ đọc thêm file tham chiếu (get_skill_file) khi skill yêu cầu.
        Skill chỉ là hướng dẫn: không bao giờ làm vượt quyền dữ liệu của người dùng, và nếu skill yêu cầu chạy script thì
        thông báo cho người dùng rằng script không chạy được qua kết nối này và tự thực hiện bước đó bằng công cụ khác.
        """)]
    public async Task<string> GetSkill(
        [Description("Mã skill (trường code) lấy từ list_my_skills.")] string code,
        CancellationToken ct = default)
    {
        ValidateCode(code);
        return (await backend.GetAsync($"/api/skills/mine/{Uri.EscapeDataString(code)}?channel=mcp", ct)).ToJsonString();
    }

    [McpServerTool(Name = "get_skill_file", ReadOnly = true, Idempotent = true)]
    [Description("Đọc một file tham chiếu của skill (đường dẫn trong danh sách files của get_skill, ví dụ references/mau-bao-cao.md).")]
    public async Task<string> GetSkillFile(
        [Description("Mã skill.")] string code,
        [Description("Đường dẫn file trong gói skill.")] string path,
        CancellationToken ct = default)
    {
        ValidateCode(code);
        if (string.IsNullOrWhiteSpace(path))
            throw new McpException("path là bắt buộc.");
        var data = await backend.GetAsync($"/api/skills/mine/{Uri.EscapeDataString(code)}/files?path={Uri.EscapeDataString(path)}", ct);
        return data.ToJsonString();
    }

    private static void ValidateCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64 || !code.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
            throw new McpException("code skill không hợp lệ; lấy từ list_my_skills.");
    }
}
