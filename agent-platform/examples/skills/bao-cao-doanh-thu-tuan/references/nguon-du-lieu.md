# Nguồn dữ liệu cho báo cáo doanh thu tuần

Tìm model bằng `search_catalog` (từ khoá `sal01`), chọn theo **mã** dưới đây rồi `describe_model` để xác nhận key cột.
Trong các mẫu, `<NGAY_DAU>` là thứ Hai của kỳ, `<NGAY_CUOI>` là ngày cuối kỳ, cùng định dạng `YYYY-MM-DD`.
Hệ thống tự hiểu theo giờ Việt Nam, và `lte` một ngày nghĩa là tính hết ngày đó, kể cả với cột ngày giờ.

## 1. Model chính: `sal01_orders` (Đơn hàng TikTok Shop)

Đồng bộ tự động từ TikTok Shop, là nguồn doanh thu chính và mới nhất.

| Key | Ý nghĩa | Vai trò |
|---|---|---|
| `r.create_time` | Thời gian đặt đơn | time |
| `r.order_id` | Mã đơn (đếm số đơn bằng `count_distinct`) | id |
| `r.status` | Trạng thái: COMPLETED, DELIVERED, IN_TRANSIT, AWAITING_SHIPMENT, CANCELLED, UNPAID | dimension |
| `r.total_amount` | Tổng thanh toán của khách: **dùng làm doanh thu** | measure (sum) |
| `r.sub_total` | Tiền hàng trước phí vận chuyển và giảm giá | measure (sum) |
| `r.seller_discount` | Giảm giá người bán | measure (sum) |
| `r.platform_discount` | Giảm giá sàn | measure (sum) |
| `r.payment_method`, `cod_label` | Phương thức / hình thức thanh toán | dimension |

### Q0: Độ mới dữ liệu

```json
{"mode":"rows","dimensions":[{"field":"r.create_time"}],"sort":[{"field":"r.create_time","dir":"desc"}],"limit":1}
```

### Q1: Tổng tuần này (Q2: giống hệt, thay ngày bằng kỳ so sánh)

```json
{
  "measures": [
    {"field":"r.total_amount","agg":"sum","key":"doanh_thu"},
    {"field":"r.order_id","agg":"count_distinct","key":"so_don"},
    {"field":"r.seller_discount","agg":"sum","key":"giam_gia_nguoi_ban"}
  ],
  "filters": [
    {"field":"r.create_time","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.create_time","op":"lte","value":"<NGAY_CUOI>"},
    {"field":"r.status","op":"not_in","value":["CANCELLED","UNPAID"]}
  ]
}
```

Danh sách trong `not_in` lấy theo tham số "Trạng thái đơn không tính doanh thu" của skill.

### Q3: Doanh thu theo ngày

```json
{
  "dimensions": [{"field":"r.create_time","grain":"day"}],
  "measures": [
    {"field":"r.total_amount","agg":"sum","key":"doanh_thu"},
    {"field":"r.order_id","agg":"count_distinct","key":"so_don"}
  ],
  "filters": [
    {"field":"r.create_time","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.create_time","op":"lte","value":"<NGAY_CUOI>"},
    {"field":"r.status","op":"not_in","value":["CANCELLED","UNPAID"]}
  ],
  "sort": [{"field":"r.create_time","dir":"asc"}]
}
```

### Q4: Đơn theo trạng thái (tính tỷ lệ huỷ; chạy cho cả hai kỳ)

```json
{
  "dimensions": [{"field":"r.status"}],
  "measures": [{"field":"r.order_id","agg":"count_distinct","key":"so_don"}],
  "filters": [
    {"field":"r.create_time","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.create_time","op":"lte","value":"<NGAY_CUOI>"}
  ]
}
```

### Q8: Doanh thu theo hình thức thanh toán (chạy cho cả hai kỳ)

```json
{
  "dimensions": [{"field":"cod_label"}],
  "measures": [
    {"field":"r.total_amount","agg":"sum","key":"doanh_thu"},
    {"field":"r.order_id","agg":"count_distinct","key":"so_don"}
  ],
  "filters": [
    {"field":"r.create_time","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.create_time","op":"lte","value":"<NGAY_CUOI>"},
    {"field":"r.status","op":"not_in","value":["CANCELLED","UNPAID"]}
  ],
  "sort": [{"field":"doanh_thu","dir":"desc"}]
}
```

Nếu `cod_label` không có dữ liệu (toàn giá trị rỗng), thử nhóm theo `r.payment_method`; vẫn không có thì bỏ phần này.

## 2. `sal01_product_performance` (Hiệu quả sản phẩm TikTok, theo ngày)

| Key | Ý nghĩa |
|---|---|
| `r.stat_date` | Ngày thống kê (time) |
| `p.title` | Tên sản phẩm |
| `r.gmv` | GMV |
| `r.orders` | Số đơn |
| `r.items_sold` | Số sản phẩm đã bán |
| `r.refunds` | Hoàn tiền |

### Q5: Top sản phẩm theo GMV

```json
{
  "dimensions": [{"field":"p.title"}],
  "measures": [
    {"field":"r.gmv","agg":"sum","key":"gmv"},
    {"field":"r.items_sold","agg":"sum","key":"da_ban"},
    {"field":"r.refunds","agg":"sum","key":"hoan_tien"}
  ],
  "filters": [
    {"field":"r.stat_date","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.stat_date","op":"lte","value":"<NGAY_CUOI>"}
  ],
  "sort": [{"field":"gmv","dir":"desc"}],
  "limit": 5
}
```

`limit` lấy theo tham số
"Số sản phẩm trong bảng top".

## 3. Nguồn phụ: báo cáo Lark (nhập tay, có thể trễ)

### `sal01_daily_report`: Daily Report

Key: `r.report_date` (time), `r.brand`, `r.shop`, `r.platform`, `r.market`, `r.pic`, `r.gmv`, `r.orders`, `r.traffic`.

### Q6: GMV theo Brand (thay `r.brand` bằng `r.shop` hoặc `r.platform` nếu cần)

```json
{
  "dimensions": [{"field":"r.brand"}],
  "measures": [
    {"field":"r.gmv","agg":"sum","key":"gmv"},
    {"field":"r.orders","agg":"sum","key":"so_don"}
  ],
  "filters": [
    {"field":"r.report_date","op":"gte","value":"<NGAY_DAU>"},
    {"field":"r.report_date","op":"lte","value":"<NGAY_CUOI>"}
  ],
  "sort": [{"field":"gmv","dir":"desc"}],
  "limit": 10
}
```

### `sal01_plan_weekly`: Kế hoạch tuần

Key: `month_date` (time, ngày đầu tháng), `r.week_label` (nhãn tuần, ví dụ "W46"; kiểm tra định dạng thật bằng
một truy vấn `rows` nhỏ), `r.brand`, `r.platform`, `r.gmv` (GMV mục tiêu).

### Q7: Kế hoạch GMV tuần này

Chạy trước một truy vấn `rows` với `limit` 20 trong tháng hiện tại để xem các giá trị `r.week_label`, chọn nhãn khớp
tuần này, rồi:

```json
{
  "measures": [{"field":"r.gmv","agg":"sum","key":"gmv_ke_hoach"}],
  "filters": [
    {"field":"month_date","op":"gte","value":"<NGAY_DAU_THANG>"},
    {"field":"month_date","op":"lte","value":"<NGAY_DAU_THANG>"},
    {"field":"r.week_label","op":"eq","value":"<NHAN_TUAN>"}
  ]
}
```

Nếu không xác định chắc chắn được nhãn tuần, bỏ phần kế hoạch, đừng đoán.

## 4. Lưu ý

- Mỗi truy vấn trả tối đa 1.000 dòng (mặc định 200), đủ cho mọi mẫu ở trên vì đều là tổng hợp.
- Phạm vi dữ liệu tự giới hạn theo công ty con / phòng ban của người dùng: hai người khác phòng có thể ra số khác nhau.
- Kế hoạch tuần (Q7) là GMV mục tiêu trên báo cáo Lark. Chỉ so tiến độ với GMV của Daily Report (Q6, cùng nguồn Lark),
  không so với doanh thu đơn TikTok (Q1).
