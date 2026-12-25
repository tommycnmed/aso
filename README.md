# CN MED – Hệ thống dữ liệu, dashboard và trợ lý AI

Mã nguồn bàn giao cho **CN MED Group**, gồm hai phần:

| Thư mục | Nội dung |
|---|---|
| [`agent-platform/`](./agent-platform) | Hệ thống nội bộ: kho dữ liệu, dashboard, báo cáo, trợ lý AI |
| [`cnmed_site/`](./cnmed_site) | Website giới thiệu công ty (Việt / Anh) và trang soạn nội dung dùng thử |

## Chức năng

| Chức năng | Mô tả | Ai dùng |
|---|---|---|
| **Dashboard** | Ứng dụng SAL-01 (kinh doanh, booking, livestream, khách hàng) và KHO-01 (tồn kho, nhập xuất); lọc, xuất Excel, hỏi AI ngay trên biểu đồ | Theo phòng ban |
| **Báo cáo** | Soạn báo cáo, gửi phòng ban khác duyệt, theo dõi kết quả | Mọi người |
| **Kho dữ liệu** | Gom dữ liệu từ Lark Base, TikTok Shop và hệ thống khác; phân dữ liệu cho phòng ban | Quản trị |
| **Tổ chức** | Hồ sơ công ty, đơn vị trực thuộc, người dùng và phân quyền | Quản trị, quản lý |
| **Kết nối AI** | Khai báo nhà cung cấp AI và khoá API cho công ty / phòng ban | Quản trị |
| **Skill AI** | Quy trình soạn sẵn để AI làm việc đúng cách của từng phòng | Quản trị soạn, mọi người dùng |
| **Kết nối Claude** | Hỏi số liệu và tạo dashboard cá nhân từ claude.ai, đúng quyền của từng người | Mọi người |
| **Nhật ký** | Lịch sử thao tác của người dùng | Quản trị |

## Chạy thử

Cần: Docker (Compose v2), khoảng 6 GB RAM trống và Internet cho lần build đầu.

```bash
cd agent-platform/deployments
docker compose up -d --build
```

Mở **http://localhost:5090** khi các dịch vụ đã chạy. Hai dashboard mẫu xuất hiện khoảng 1 phút sau khi API khởi động.

| Tài khoản | Vai trò | Dùng để xem |
|---|---|---|
| `admin` | Quản trị công ty | Toàn bộ chức năng |
| `kinhdoanh` | Quản lý phòng Kinh doanh – CSKH | Dashboard SAL-01, duyệt báo cáo |
| `nhanvien` | Nhân viên Kinh doanh | Góc nhìn của nhân viên |
| `kho` | Quản lý kho | Dashboard KHO-01 |
| `marketing` · `ketoan` · `vanhanh` | Marketing · Kế toán · Vận hành sàn | Góc nhìn phòng ban khác |

Mật khẩu ban đầu của mọi tài khoản: `Cnmed@2026`.

> **Số liệu đang thấy là dữ liệu mẫu.** Tên nhân sự, khách hàng, doanh thu và tồn kho đều là giả lập, không phải số liệu thật của CN MED.

Hướng dẫn sử dụng có ảnh minh hoạ: http://localhost:5090/guide/, hoặc mở trực tiếp [`agent-platform/deployments/guide/index.html`](./agent-platform/deployments/guide/index.html).

## Đưa lên máy chủ thật

Hướng dẫn từng bước: [`Triển khai trên server Linux`](./agent-platform/deployments/guide/10-trien-khai-server-linux.html). Tham khảo thêm [`agent-platform/deployments/README.md`](./agent-platform/deployments/README.md). Ba việc bắt buộc trước lần chạy đầu tiên:

1. Đặt `PUBLIC_BASE_URL` thành địa chỉ HTTPS của công ty.
2. Đổi toàn bộ mật khẩu trong `.env`.
3. Quyết định có nạp dữ liệu mẫu hay không (`SEED_DEMO_DATA`).

## Cấu trúc mã nguồn

```text
agent-platform/
├── deployments/      Docker Compose, cấu hình đăng nhập, dữ liệu ban đầu
├── examples/         Skill mẫu
└── mvp/
    ├── be/           API – .NET 9, PostgreSQL, Redis, RabbitMQ
    ├── fe/           Ứng dụng web – Angular 20 (Nx)
    └── mcp/          Cổng kết nối Claude – .NET 9
cnmed_site/           Website tĩnh: index.html, cms.html
```

Dành cho lập trình viên: [`mvp/fe/WORKSPACE.md`](./agent-platform/mvp/fe/WORKSPACE.md) và [`mvp/mcp/README.md`](./agent-platform/mvp/mcp/README.md).

| Việc | Lệnh |
|---|---|
| Kiểm thử API | `cd agent-platform/mvp/be && dotnet test` |
| Kiểm thử cổng Claude | `cd agent-platform/mvp/mcp && dotnet test AppCore.McpServer.Tests` |
| Chạy web khi phát triển | `cd agent-platform/mvp/fe && npm ci && npm run start:tenant` |

## Website công ty

```bash
cd cnmed_site
python3 -m http.server 8080
```

Mở http://localhost:8080/index.html và http://localhost:8080/cms.html trong cùng một trình duyệt.

Trang `cms.html` là bản dùng thử: nội dung chỉ lưu trong trình duyệt đang mở, không có đăng nhập và không dùng chung giữa nhiều người. Cần nối với máy chủ thật trước khi dùng chính thức.
