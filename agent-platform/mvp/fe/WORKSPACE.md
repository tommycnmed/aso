# Ứng dụng web

Nx 21, Angular 20 (Signals), ng-zorro-antd, Tailwind 3.

## Cấu trúc

```text
apps/tenant-plane/        Ứng dụng web
libs/core/                Đăng nhập, gọi API, cấu hình, đa ngôn ngữ, khung giao diện
libs/shared/              Thành phần dùng chung; dashboard-runtime vẽ widget và dashboard
libs/domains/             Mỗi chức năng một thư viện:
  agent  ai  audit  dashboard-studio (trình xem)  data-hub  report  skill-hub  user
```

Thư viện trong `domains` không phụ thuộc lẫn nhau; ESLint kiểm tra quy tắc này.

## Lệnh

```bash
npm ci
npm run start:tenant            # http://localhost:5200
npm run build:tenant
npx nx test domain-report       # kiểm thử một thư viện
npm run lint
```

Bản chạy phát triển gọi `/api` và `/sso` qua hệ thống Docker đang chạy ở cổng 5090 (`apps/tenant-plane/proxy.conf.json`). Cần thêm `http://localhost:5200/*` vào *Valid redirect URIs* của client `tenant-plane` trong Keycloak.

Thứ tự HTTP interceptor trong `app.config.ts` là auth → tenant → error; đổi thứ tự sẽ làm sai phần xử lý lỗi.
