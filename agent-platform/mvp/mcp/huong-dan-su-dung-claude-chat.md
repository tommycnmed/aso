# Hướng dẫn sử dụng Claude chat với dữ liệu công ty

> Dành cho: nhân viên các phòng ban (không cần biết kỹ thuật).
> Tên nút trên Claude có thể khác đôi chút so với mô tả.

## 1. Bạn làm được gì

Sau khi kết nối Claude với hệ thống của công ty, bạn có thể gõ câu hỏi bằng tiếng Việt bình thường để:

- **Hỏi số liệu** trong Kho dữ liệu, ví dụ doanh thu, đơn hàng, hiệu quả kênh bán.
- **Tạo dashboard** (bảng biểu đồ) chỉ bằng một câu yêu cầu, và nhận lại đường link để mở xem.
- **Dùng các "skill" của phòng ban**: đây là những quy trình làm việc soạn sẵn, ví dụ báo cáo tuần, để Claude làm đúng cách của phòng bạn.

Bạn chỉ xem được dữ liệu của công ty và phòng ban mình, giống hệt quyền của bạn trên website.

## 2. Cần chuẩn bị gì

- Một tài khoản Claude (claude.ai). Tính năng kết nối có thể yêu cầu gói trả phí; nếu không thấy mục kết nối, hãy hỏi quản trị viên.
- Tài khoản đăng nhập website công ty (email và mật khẩu bạn vẫn dùng hằng ngày).
- Địa chỉ kết nối: `https://<tên-miền>/mcp`.
- Mã ứng dụng (OAuth Client ID): `claude-mcp`.

Email tài khoản Claude **không cần trùng** với email công ty. Hệ thống nhận ra bạn qua bước đăng nhập tài khoản công ty ở mục 3.

## 3. Kết nối lần đầu (chỉ làm một lần)

1. Mở [claude.ai](https://claude.ai) và đăng nhập.
2. Vào **Settings (Cài đặt)** → **Connectors (Kết nối)**.
3. Chọn **Add custom connector (Thêm kết nối tuỳ chỉnh)**.
4. Điền tên, ví dụ `Dữ liệu công ty`, và dán `https://<tên-miền>/mcp` vào ô địa chỉ.
5. Mở **Advanced settings (Cài đặt nâng cao)**:
   - Ô **OAuth Client ID**: điền `claude-mcp`.
   - Ô **OAuth Client Secret**: để trống.

   Bước này bắt buộc. Nếu bỏ qua, Claude sẽ báo *"Không thể đăng ký với dịch vụ đăng nhập…"*.
6. Bấm **Add**, rồi bấm **Connect**. Một trang đăng nhập của công ty hiện ra: nhập email và mật khẩu website công ty.
7. Khi thấy trạng thái đã kết nối là xong.

Trong mỗi cuộc trò chuyện mới, kiểm tra kết nối `Dữ liệu công ty` đang bật (nút công cụ cạnh ô nhập tin nhắn).

Lần đầu Claude dùng kết nối, nó sẽ hỏi xin phép. Bạn có thể chọn cho phép một lần hoặc luôn cho phép.

## 4. Hỏi số liệu

Cứ hỏi như hỏi một đồng nghiệp. Câu hỏi càng rõ thì kết quả càng đúng. Một câu hỏi tốt có 3 phần:

| Phần | Ví dụ |
|---|---|
| Số liệu gì | doanh thu, số đơn hàng, chi phí quảng cáo |
| Thời gian nào | tháng này, tuần trước, từ 01/10 đến 31/10 |
| Chia theo gì (nếu cần) | theo ngày, theo kênh, theo sản phẩm |

Ví dụ:

- *"Tổng doanh thu tháng này là bao nhiêu, so với tháng trước tăng hay giảm?"*
- *"Top 10 sản phẩm bán chạy nhất tuần trước."*
- *"Doanh thu theo từng kênh trong tháng 10, kênh nào giảm mạnh nhất?"*

Nếu chưa biết có những dữ liệu gì, hãy hỏi: *"Tôi xem được những dữ liệu nào?"*

## 5. Tạo dashboard

Gõ yêu cầu bắt đầu bằng "tạo dashboard" (hoặc chọn lệnh `build-dashboard` nếu Claude hiển thị), ví dụ:

> Tạo dashboard tổng doanh thu tháng này so với tháng trước, kèm nhận định.

Claude sẽ:

1. Tìm và đọc số liệu liên quan.
2. Nêu kế hoạch dashboard (gồm những biểu đồ gì).
3. Dựng dashboard và gửi lại **đường link**.

Bấm vào link để mở dashboard trên website công ty (cần đăng nhập website).

Một số điều nên biết:

- Dashboard mới tạo **chỉ mình bạn xem được**. Muốn chia sẻ cho người khác, hãy nhờ quản trị viên hoặc trưởng phòng.
- Muốn sửa, cứ nói tiếp trong cùng cuộc trò chuyện: *"Thêm biểu đồ theo kênh"*, *"Đổi sang xem theo tuần"*.
- Muốn xem lại các dashboard đã tạo: *"Liệt kê các dashboard của tôi."*

## 6. Dùng skill của phòng ban

Skill là quy trình soạn sẵn cho một việc cụ thể, do công ty hoặc phòng ban của bạn chuẩn bị. Khi dùng skill, Claude làm theo đúng mẫu và quy ước của phòng bạn.

- Xem danh sách: *"Tôi có những skill nào?"*
- Dùng skill: gọi tên việc cần làm, ví dụ *"Làm báo cáo tuần kinh doanh theo skill của phòng."*

Mỗi phòng ban có bộ skill riêng, nên danh sách của bạn có thể khác đồng nghiệp ở phòng khác. Nếu bạn thuộc nhiều phòng ban, Claude có thể hỏi bạn đang làm việc cho phòng nào.

Nếu cần thêm hoặc chỉnh skill, hãy liên hệ trưởng phòng hoặc quản trị viên.

## 7. Lưu ý quan trọng

- **Luôn kiểm tra lại số liệu quan trọng.** Claude có thể hiểu sai câu hỏi. Trước khi đưa số vào báo cáo chính thức, hãy đối chiếu với dashboard hoặc hỏi lại Claude: *"Số này được tính như thế nào?"*
- **Nhận định của AI là gợi ý**, không thay cho đánh giá của bạn.
- **Dữ liệu bạn hỏi sẽ xuất hiện trong cuộc trò chuyện trên Claude.** Không chia sẻ cuộc trò chuyện có số liệu nội bộ ra ngoài công ty.
- **Không đưa mật khẩu** cho Claude trong ô chat. Việc đăng nhập chỉ diễn ra ở trang đăng nhập của công ty.
- Các thao tác của bạn qua Claude được hệ thống ghi nhận, giống như khi dùng website.

## 8. Khi gặp sự cố

| Hiện tượng | Cách xử lý |
|---|---|
| Khi bấm Connect, Claude báo *"Không thể đăng ký với dịch vụ đăng nhập…"* | Chưa điền Client ID. Xoá kết nối, thêm lại và điền `claude-mcp` ở ô **OAuth Client ID** trong **Advanced settings** (mục 3, bước 5) |
| Claude trả lời chung chung, không có số liệu công ty | Kiểm tra kết nối `Dữ liệu công ty` đã bật trong cuộc trò chuyện chưa |
| Báo cần đăng nhập lại / hết phiên | Vào Settings → Connectors, bấm kết nối lại và đăng nhập tài khoản công ty |
| "Không có quyền" hoặc không tìm thấy dữ liệu | Dữ liệu đó nằm ngoài phạm vi phòng ban của bạn. Liên hệ trưởng phòng hoặc quản trị viên nếu bạn cần quyền |
| Số liệu có vẻ sai | Hỏi Claude cách tính và khoảng thời gian đã dùng; nói rõ lại yêu cầu. Nếu vẫn sai, báo quản trị viên |
| Link dashboard không mở được | Đăng nhập website công ty trước rồi mở lại link |
| Không thấy skill mong muốn | Skill chưa được gán cho phòng ban của bạn. Liên hệ trưởng phòng |

Hỗ trợ: `<kênh liên hệ quản trị viên>`.

## 9. Câu hỏi thường gặp

**Tôi có thấy dữ liệu của phòng khác không?**
Không. Bạn chỉ thấy dữ liệu đúng theo quyền của tài khoản công ty.

**Claude có sửa hay xoá dữ liệu công ty không?**
Không. Claude chỉ đọc số liệu và tạo dashboard của riêng bạn.

**Tôi dùng trên điện thoại được không?**
Sau khi kết nối trên web, kết nối thường dùng được trong ứng dụng Claude trên điện thoại với cùng tài khoản.

**Tôi nghỉ việc hoặc đổi phòng ban thì sao?**
Quyền truy cập thay đổi theo tài khoản công ty của bạn, không cần làm gì thêm trên Claude.
