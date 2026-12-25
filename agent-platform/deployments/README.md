# Triển khai

Mọi lệnh chạy trong thư mục `agent-platform/deployments`.

## Dịch vụ

Người dùng chỉ truy cập qua `gateway`; cơ sở dữ liệu và các dịch vụ nền không mở cổng ra ngoài.

| Đường dẫn | Dịch vụ | Vai trò |
|---|---|---|
| `/` | `web` | Ứng dụng web |
| `/api/` | `api` | API |
| `/sso/` | `keycloak` | Đăng nhập |
| `/mcp` | `mcp` | Kết nối Claude |
| `/guide/` | `guide` | Hướng dẫn sử dụng |
| (nội bộ) | `postgres`, `redis`, `rabbitmq`, `storage` | Dữ liệu, bộ đệm, hàng đợi, kho file |

`migrator`, `storage-permission` và `storage-init` chạy một lần rồi dừng. Trạng thái `Exited (0)` là bình thường.

## Chạy tại máy

```bash
docker compose up -d --build      # build và chạy
docker compose ps                 # trạng thái
docker compose logs -f api        # nhật ký API
docker compose down               # dừng, giữ dữ liệu
```

## Triển khai lên máy chủ

1. Tạo cấu hình: `cp .env.example .env`.
2. Trong `.env`, đặt `PUBLIC_BASE_URL=https://<tên-miền>` và đổi tất cả mật khẩu. Các giá trị này chỉ được ghi vào cơ sở dữ liệu và Keycloak ở **lần chạy đầu tiên**; sửa `.env` về sau không tự đổi mật khẩu đã tạo.
3. Đặt reverse proxy có HTTPS (nginx, Caddy, Cloudflare Tunnel…) chuyển toàn bộ tên miền về `127.0.0.1:5090`, kèm hai header `X-Forwarded-Proto` và `X-Forwarded-Host`. Ví dụ nginx:

   ```nginx
   location / {
       proxy_pass http://127.0.0.1:5090;
       proxy_http_version 1.1;
       proxy_set_header Host $host;
       proxy_set_header X-Forwarded-Proto https;
       proxy_set_header X-Forwarded-Host $host;
       proxy_set_header X-Forwarded-Port 443;
       proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
       proxy_read_timeout 3600s;
       client_max_body_size 100m;
   }
   ```

4. Chạy `docker compose up -d --build`, đăng nhập `admin`, đổi mật khẩu các tài khoản tạo sẵn.

> Keycloak trong bộ này chạy ở chế độ phát triển (`start-dev`), đủ cho dùng thử và nội bộ. Trước khi vận hành chính thức, nên chuyển sang chế độ production với cơ sở dữ liệu riêng và có lịch sao lưu.

## Dữ liệu mẫu

`migrator` nạp dữ liệu ở lần chạy đầu và bỏ qua nếu đã có, nên chạy lại `up` không ghi đè gì.

| File | Nội dung |
|---|---|
| `seed/01_company.sql` | Hồ sơ CN MED, hai đơn vị trực thuộc, 7 người dùng (luôn nạp) |
| `seed/02_demo_data.sql` | 43 bộ dữ liệu giả lập, 120 ngày gần nhất: Lark, TikTok Shop, kho hàng |
| `seed/03_demo_extra.sql` | Báo cáo, kết nối AI và nhật ký mẫu |
| `seed/04_demo_skill.sql` | Skill mẫu "Báo cáo doanh thu tuần" (từ `examples/skills`) |

API tự dựng dashboard SAL-01 và KHO-01 từ các bộ dữ liệu này.



**Chuyển sang dữ liệu thật:** nên bắt đầu bằng hệ thống trống để số mẫu không lẫn với số thật. Lệnh dưới đây **xoá toàn bộ dữ liệu**, gồm cả người dùng đã tạo:

```bash
docker compose down -v
# đặt SEED_DEMO_DATA=false trong .env
docker compose up -d
```

Sau khi các bảng Lark và dữ liệu TikTok Shop đã đồng bộ, khởi động lại API (`docker compose restart api`) để hệ thống dựng dashboard.

## Tài liệu hướng dẫn sử dụng

Nằm trong `guide/`: `index.html` là mục lục, `01-…` đến `10-…` là từng phần, ảnh ở `guide/images/`. Đây là HTML tĩnh; sửa file là có hiệu lực ngay, không cần build lại.

## Kết nối dữ liệu thật

- **Lark Base / TikTok Shop:** điền `LARK_APP_ID`, `LARK_APP_SECRET`, `TIKTOK_APP_KEY`, `TIKTOK_APP_SECRET` trong `.env`, chạy `docker compose up -d api`, rồi vào **Kho dữ liệu** để kết nối. Khi để trống, nút đồng bộ chạy ở chế độ mô phỏng.
- **Hệ thống khác đẩy dữ liệu vào:** gọi `POST /api/data-hub/ingest/{nguồn}/{loại}/batch` với header `X-Tenant-ID: CNMED` và body `{"records":[{"externalId":"1","payload":"{\"ten\":\"A\"}"}]}` (`payload` là chuỗi JSON). Token lấy theo kiểu `client_credentials` bằng client `data-sync-ingest` và `KEYCLOAK_INGEST_SECRET`.
- **AI trả lời thật:** vào **Kết nối AI**, nhập khoá API của nhà cung cấp. Khi chưa có khoá, câu trả lời là mô phỏng.
- **Claude:** cần tên miền HTTPS công khai. Xem [`../mvp/mcp/README.md`](../mvp/mcp/README.md).

## Quản trị tài khoản đăng nhập

Thêm và khoá người dùng ngay trong ứng dụng, mục **Tổ chức**. Trang quản trị Keycloak chỉ mở trên máy chủ, tại `http://localhost:8091/sso/admin/` (tài khoản `admin`, mật khẩu `KEYCLOAK_ADMIN_PASSWORD`).

## Sao lưu

```bash
docker compose exec -T postgres pg_dump -U appcore -Fc appcore > cnmed-$(date +%F).dump
```

Sao lưu thêm volume `keycloak-data` (tài khoản đăng nhập), `storage-data` (file) và `api-keys` (khoá mã hoá; mất khoá này thì phải nhập lại khoá AI và kết nối lại nguồn dữ liệu).

## Sự cố thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| Cổng 5090 hoặc 8091 đã bị dùng | Đổi `GATEWAY_PORT` / `KEYCLOAK_ADMIN_PORT`. Nếu đổi `GATEWAY_PORT` thì sửa cả `PUBLIC_BASE_URL` trước lần chạy đầu |
| Đăng nhập báo "Invalid parameter: redirect_uri" | `PUBLIC_BASE_URL` khác địa chỉ đang mở, hoặc được sửa sau lần chạy đầu. Sửa *Valid redirect URIs* của client `tenant-plane` trong Keycloak |
| Dashboard trống ngay sau khi cài | Chờ khoảng 1 phút rồi tải lại; xem `docker compose logs api` với từ khoá `Seed ứng dụng` |
| API không khởi động | Xem `docker compose logs migrator` |
