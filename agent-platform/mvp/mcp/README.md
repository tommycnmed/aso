# Cổng kết nối Claude (MCP)

Cho phép nhân viên hỏi số liệu và tạo dashboard từ claude.ai. Quyền dữ liệu do API quyết định theo tài khoản đăng nhập, giống hệt trên web.

Hướng dẫn cho người dùng cuối: [huong-dan-su-dung-claude-chat.md](huong-dan-su-dung-claude-chat.md).

## Kết nối

Cần địa chỉ HTTPS công khai; `localhost` không dùng được vì claude.ai gọi từ Internet.

1. Trên claude.ai, vào phần Connectors và thêm custom connector với địa chỉ `https://<tên-miền>/mcp`.
2. Trong phần nâng cao, điền OAuth Client ID là `claude-mcp`, để trống Client Secret.
3. Bấm Connect và đăng nhập bằng tài khoản công ty.

Client `claude-mcp` đã có sẵn trong cấu hình đăng nhập đi kèm.

## Công cụ

| Công cụ | Việc làm |
|---|---|
| `whoami` | Cho biết đơn vị, phòng ban, vai trò của người dùng |
| `search_catalog`, `describe_model` | Tìm và mô tả dữ liệu người dùng được xem |
| `run_query` | Truy vấn chỉ đọc (mặc định 200 dòng, tối đa 1.000) |
| `build_dashboard`, `list_my_dashboards` | Tạo và liệt kê dashboard cá nhân |
| `list_my_skills`, `get_skill`, `get_skill_file` | Đọc skill được gán cho phòng ban |

Dashboard tạo từ Claude chỉ người tạo và quản trị viên mở được. Trường thông tin cá nhân luôn bị che.

## Phát triển

```bash
cd AppCore.McpServer && dotnet run          # chạy tại máy
cd AppCore.McpServer.Tests && dotnet test   # kiểm thử
```

Cấu hình qua biến môi trường: `Auth__Authority`, `Auth__MetadataAddress`, `Auth__Audience`, `Auth__PublicUrl`, `Backend__BaseUrl`, `Backend__DefaultTenant`, `Frontend__BaseUrl`. Giá trị đang dùng nằm trong `deployments/docker-compose.yml`.
