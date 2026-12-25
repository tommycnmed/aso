---
name: bao-cao-doanh-thu-tuan
description: >
  Lập báo cáo doanh thu tuần này từ Kho dữ liệu: tổng doanh thu, số đơn, giá trị đơn
  trung bình, so sánh với cùng kỳ tuần trước, doanh thu theo ngày, top sản phẩm và các điểm cần chú ý.
  Dùng khi người dùng hỏi "doanh thu tuần này", "báo cáo tuần", "tuần này bán được bao nhiêu",
  "so sánh doanh thu với tuần trước".
---

# Báo cáo doanh thu tuần này

Skill này hướng dẫn lập báo cáo doanh thu tuần hiện tại (từ thứ Hai đến hôm nay) cho {{ten_cong_ty}},
so với **cùng số ngày** của tuần trước. Chỉ dùng số liệu trả về từ các công cụ của Kho dữ liệu.
Không ước đoán, không bịa số.

Tài liệu kèm theo:
- `references/nguon-du-lieu.md`: các model, cột và mẫu Query Spec cần dùng.
- `references/mau-bao-cao.md`: bố cục báo cáo trả cho người dùng.

Đọc cả hai file bằng `get_skill_file` trước khi truy vấn.

## Quy trình

### Bước 1: Xác định phạm vi và khoảng thời gian

1. Gọi `whoami` để biết người dùng thuộc công ty con, phòng ban nào. Ghi phạm vi này vào phần đầu báo cáo.
2. Lấy ngày hôm nay theo giờ Việt Nam (UTC+7). Tính:
   - **Tuần này**: từ 00:00 thứ Hai tuần này đến hết hôm nay.
   - **Kỳ so sánh**: từ 00:00 thứ Hai tuần trước đến hết ngày tương ứng của tuần trước (cùng số ngày).
   - Ví dụ hôm nay là thứ Bảy 15/11: tuần này là 10/11 đến 15/11, kỳ so sánh là 03/11 đến 08/11.
3. Nếu hôm nay là thứ Hai và người dùng không nói rõ, hỏi lại: họ muốn xem tuần này (mới có 1 ngày) hay tuần trước đã đủ 7 ngày.

### Bước 2: Tìm model

Gọi `search_catalog` với từ khoá `sal01`, lấy `id` của các model theo **mã** (`code`) trong
`references/nguon-du-lieu.md`. Không dùng id cũ từ cuộc trò chuyện khác. Gọi `describe_model` cho từng model
sẽ dùng để chắc chắn key cột còn đúng. Nếu key cột khác tài liệu, dùng key từ `describe_model`.
Trước khi chạy Q8, xem giá trị thật của `cod_label` bằng một truy vấn nhóm theo cột này (không lọc), vì nhãn có thể là
"COD", "Thanh toán khi nhận hàng" hoặc tương tự.

### Bước 3: Kiểm tra độ mới của dữ liệu

Chạy truy vấn kiểm tra độ mới (mẫu Q0) trên model đơn hàng. Nếu đơn mới nhất cũ hơn **2 ngày** so với hôm nay,
ghi cảnh báo nổi bật ở đầu báo cáo: "Dữ liệu đơn hàng mới cập nhật đến <ngày>, số liệu tuần này có thể thiếu."
Vẫn lập báo cáo, nhưng không kết luận tăng/giảm cho những ngày chưa có dữ liệu.

### Bước 4: Truy vấn số liệu

Chạy lần lượt các mẫu trong `references/nguon-du-lieu.md`:

| Mẫu | Nội dung | Bắt buộc |
|---|---|---|
| Q1 | Tổng doanh thu, số đơn, AOV tuần này | Có |
| Q2 | Cùng chỉ số của kỳ so sánh | Có |
| Q3 | Doanh thu theo ngày của tuần này | Có |
| Q4 | Đơn theo trạng thái (tỷ lệ huỷ) | Có |
| Q5 | Top {{so_luong_top}} sản phẩm theo GMV | Có |
| Q8 | Doanh thu theo hình thức thanh toán (COD / trả trước) | Có |
| Q6 | GMV theo Brand / Shop / Nền tảng (báo cáo Lark) | Không, chỉ khi có dữ liệu trong tuần |
| Q7 | Kế hoạch GMV tuần (báo cáo Lark) | Không, chỉ khi có dữ liệu trong tuần |

Quy tắc khi truy vấn:
- Doanh thu tính trên đơn **không thuộc** các trạng thái: {{trang_thai_loai_tru}}.
- Luôn dùng bộ lọc thời gian `gte` / `lte` với ngày dạng `YYYY-MM-DD` đã tính ở Bước 1, không dùng `relative`
  cho báo cáo này, để hai kỳ có cùng số ngày.
- Truy vấn lỗi: đọc thông báo lỗi, sửa Query Spec (thường do sai key cột) và chạy lại tối đa 2 lần.
  Nếu vẫn lỗi, bỏ phần đó và ghi rõ trong báo cáo "Chưa lấy được <phần>: <lý do>".
- Q6, Q7 lấy từ báo cáo Lark nhập tay, có thể trễ hoặc thiếu. Nếu không có dòng nào trong tuần này, bỏ qua
  và ghi một dòng "Báo cáo Lark chưa có số liệu tuần này".

### Bước 5: Tính toán và nhận định

- % thay đổi = (tuần này − kỳ so sánh) / kỳ so sánh × 100, làm tròn 1 chữ số thập phân. Kỳ so sánh bằng 0 thì ghi "không so sánh được".
- AOV = doanh thu / số đơn tính doanh thu.
- Tỷ lệ huỷ = số đơn CANCELLED / tổng số đơn trong kỳ.
- Mục tiêu doanh thu tuần: **{{muc_tieu_tuan}}** VNĐ. Nếu lớn hơn 0:
  - % đạt = doanh thu tuần này / mục tiêu × 100.
  - Tiến độ kỳ vọng = số ngày đã qua trong tuần / 7 × 100 (ví dụ thứ Năm là 4/7 ≈ 57%).
  - Ghi "đúng tiến độ" nếu % đạt ≥ tiến độ kỳ vọng, ngược lại ghi "chậm tiến độ" kèm số tiền còn thiếu so với kỳ vọng.
  - Nếu bằng 0: bỏ dòng mục tiêu, không tự đặt mục tiêu.
- Tỷ trọng COD = doanh thu đơn COD / tổng doanh thu (từ Q8). So sánh với kỳ trước; COD tăng thường kéo theo rủi ro huỷ/hoàn,
  có thể nêu như một câu hỏi gợi ý kiểm tra nếu tỷ lệ huỷ cũng tăng.
- Đánh dấu ⚠️ khi doanh thu hoặc số đơn giảm quá {{nguong_canh_bao}}% so với kỳ so sánh, hoặc tỷ lệ huỷ tăng
  quá {{nguong_canh_bao}} điểm phần trăm.
- Nhận định tối đa 3 ý, mỗi ý dựa trên một con số cụ thể trong báo cáo. Không đưa nguyên nhân mà dữ liệu không cho thấy;
  nếu cần, viết dưới dạng câu hỏi gợi ý kiểm tra.

### Bước 6: Trình bày

Trả lời theo đúng bố cục trong `references/mau-bao-cao.md`, bằng tiếng Việt, định dạng tiền VNĐ có dấu chấm
phân cách hàng nghìn (ví dụ 1.234.567.890 ₫; số lớn có thể viết 1,23 tỷ ₫).

### Bước 7: Dashboard (tuỳ chọn)

Tự động tạo dashboard: **{{tao_dashboard}}**.

- Nếu là `true`: sau khi trả báo cáo, gọi `build_dashboard` với các truy vấn Q1, Q2, Q3, Q5 đã chạy thành công
  (KPI doanh thu / số đơn / AOV có so sánh tuần trước, biểu đồ cột doanh thu theo ngày, biểu đồ tròn theo hình thức
  thanh toán (Q8), bảng top sản phẩm, khối nhận định). Đặt tên "Doanh thu tuần <dd/MM> – <dd/MM>". Gửi kèm đường link trả về.
- Nếu là `false`: chỉ hỏi ở cuối báo cáo "Bạn có muốn tạo dashboard cho báo cáo này không?".

## Không được làm

- Không tự mở rộng phạm vi dữ liệu ngoài quyền của người dùng; nếu công cụ báo "Không có quyền", ghi rõ trong báo cáo.
- Không hiển thị thông tin cá nhân khách hàng (mã khách hàng, mã vận đơn) trong báo cáo.
- Không cộng GMV từ báo cáo Lark với doanh thu đơn TikTok: đây là hai nguồn khác nhau, có thể trùng nhau.
