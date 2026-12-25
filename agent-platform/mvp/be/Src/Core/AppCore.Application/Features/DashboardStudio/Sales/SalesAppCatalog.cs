using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using AppCore.Domain.Enums;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using static AppCore.Application.Features.DashboardStudio.Sales.SalesSpecBuilders;

namespace AppCore.Application.Features.DashboardStudio.Sales;

public static class SalesAppCatalog
{
    public static AppCatalog Definition => new("SAL-01", "kinh doanh", AppCode, AppName, AppIcon, AppDescription, Department, 10,
        Datasets, Models, Widgets, Pages, Menu);

    public const string AppCode = "sal-01";
    public const string AppName = "SAL-01_Quản lý và báo cáo kinh doanh_CN MED";
    public const string AppIcon = "bar-chart";
    public const string AppDescription = "Quản lý và báo cáo kinh doanh — phòng Kinh doanh - CSKH (chuyển từ Lark Base App SAL-01)";
    public static readonly string Department = DepartmentEnum.SALES_CS.ToString();

    private const string FileBaseUrl = "https://cnmedgroup.sg.larksuite.com/wiki/CdOEwhXHhizrbnkj0atlnIxAg3d";
    private const string LarkSource = "Lark (wiki SAL-01)";

    private const string MoneyFmt = "money:VND:compact";
    private const string Number = "number:0";
    private const string Percent = "percent:1";

    private static readonly Dictionary<string, string> TikTokLabels = new()
    {
        ["orders"] = "TikTok Shop › Đơn hàng",
        ["live_sessions"] = "TikTok Shop › Hiệu quả livestream",
        ["live_products"] = "TikTok Shop › Sản phẩm trong livestream",
        ["videos"] = "TikTok Shop › Hiệu quả video",
        ["product_performance"] = "TikTok Shop › Hiệu quả sản phẩm",
        ["products"] = "TikTok Shop › Sản phẩm",
    };

    public static IReadOnlyList<SalesDatasetSpec> Datasets { get; } =
    [
        new("kpi_monthly", null, "tblms1hfDoE5yJfp", "5.1. KPI hàng tháng",
        [
            Date("set_date", Lark("Ngày thiết lập"), "Ngày thiết lập"),
            Option("team", Lark("Team"), "Team"),
            Person("leader", Lark("Leader phân bổ"), "Leader phân bổ"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Money("revenue", Lark("Doanh số"), "Doanh số"),
            Pct("ac", Lark("%AC"), "%AC"),
            Int("videos", Lark("Số lượng video"), "Số lượng video"),
            Text("extra_task", Lark("Task vụ ngoài"), "Task vụ ngoài"),
            Pct("growth", Lark("% tăng trưởng doanh thu (theo tháng)"), "% tăng trưởng doanh thu (theo tháng)"),
            Bool("confirmed", Lark("Nhân sự xác nhận"), "Nhân sự xác nhận"),
        ]),

        new("perf_monthly", null, "tblBDm3EE0EKX5cz", "5.2. Hiệu suất nhân sự tháng",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Option("team", Lark("Team"), "Team"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Money("kpi_revenue", Lark("KPI doanh số"), "KPI doanh số"),
            Money("revenue", Lark("Doanh số thực tế"), "Doanh số thực tế"),
            Pct("completion", Lark("% hoàn thành KPI"), "% hoàn thành KPI"),
            Int("videos", Lark("Số video thực tế"), "Số video thực tế"),
            Pct("ac", Lark("%AC thực tế"), "%AC thực tế"),
            Option("rating", Lark("Đánh giá"), "Đánh giá"),
        ]),

        new("content", null, "tblovTkPCP37uOSI", "1.1. Quản lý Content_Media (Ads)",
        [
            Text("code", Lark("Mã content"), "Mã content"),
            Option("topic", Lark("Chủ đề"), "Chủ đề"),
            Option("channel", Lark("Kênh"), "Kênh"),
            Person("manager", Lark("Quản lý team Content_Media"), "Quản lý team Content_Media"),
            Person("pic", Lark("P.I.C"), "P.I.C"),
            Person("reviewer", Lark("Người duyệt"), "Người duyệt"),
            Person("media_staff", Lark("Nhân sự Media"), "Nhân sự Media"),
            Date("deadline_content", Lark("Deadline content"), "Deadline content"),
            Date("deadline_media", Lark("Deadline media"), "Deadline media"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
            Text("brief_link", "$['Link Content brief'].link", "Link Content brief", DisplayTypes.Url),
            Text("content_link", "$['Link nội dung'].link", "Link nội dung", DisplayTypes.Url),
            Text("note", Lark("NOTE"), "Ghi chú"),
        ]),

        new("bk_daily", null, "tbl8ReOWUpY4azQj", "Báo cáo booking daily",
        [
            Date("report_date", Lark("Ngày"), "Ngày"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("brand", Lark("Brand"), "Brand"),
            Int("contacts", Lark("Số lượng liên hệ"), "Số lượng liên hệ"),
            Int("accepted", Lark("Số lượng nhận booking"), "Số lượng nhận booking"),
            Int("videos_returned", Lark("Số video đã trả"), "Số video đã trả"),
            Int("sold", Lark("Lượt bán"), "Lượt bán"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Money("cost", Lark("Chi phí booking"), "Chi phí booking"),
            Int("returns", Lark("Hàng hoàn"), "Hàng hoàn"),
        ]),

        new("bk_weekly", null, "tblh1ZyQfxmVLR0v", "Báo cáo booking weekly",
        [
            Text("week", Lark("Tuần"), "Tuần"),
            Date("week_start", Lark("Ngày bắt đầu tuần"), "Ngày bắt đầu tuần"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("brand", Lark("Brand"), "Brand"),
            Money("target_revenue", Lark("Mục tiêu doanh thu"), "Mục tiêu doanh thu"),
            Int("contacts", Lark("Số lượng liên hệ"), "Số lượng liên hệ"),
            Int("accepted", Lark("Số lượng nhận booking"), "Số lượng nhận booking"),
            Int("videos_returned", Lark("Số video đã trả"), "Số video đã trả"),
            Int("sold", Lark("Lượt bán"), "Lượt bán"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Money("cost", Lark("Chi phí booking"), "Chi phí booking"),
            Int("returns", Lark("Hàng hoàn"), "Hàng hoàn"),
        ]),

        new("bk_monthly", null, "tblm2yNOuZm5ZekR", "Báo cáo booking monthly",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Money("target_revenue", Lark("Mục tiêu doanh thu"), "Mục tiêu doanh thu"),
            Int("contacts", Lark("Số lượng liên hệ"), "Số lượng liên hệ"),
            Int("accepted", Lark("Số lượng nhận booking"), "Số lượng nhận booking"),
            Int("videos_returned", Lark("Số video đã trả"), "Số video đã trả"),
            Int("sold", Lark("Lượt bán"), "Lượt bán"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Money("cost", Lark("Chi phí booking"), "Chi phí booking"),
            Int("returns", Lark("Hàng hoàn"), "Hàng hoàn"),
        ]),

        new("scripts", null, "tblWijaprl4l5P01", "2.2.2. Kịch bản Booking",
        [
            Text("name", Lark("Tên kịch bản"), "Tên kịch bản"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("category", Lark("Ngành hàng"), "Ngành hàng"),
            Text("description", Lark("Mô tả"), "Mô tả"),
            Text("link", "$['Link kịch bản'].link", "Link kịch bản", DisplayTypes.Url),
            Person("owner", Lark("Người phụ trách"), "Người phụ trách"),
        ]),

        new("rank_affiliate", null, "tblOeBDW2cihHQe4", "2.2.8. Cấu hình rank Affiliate",
        [
            Text("rank", Lark("Rank"), "Rank"),
            Money("gmv_min", Lark("GMV tối thiểu"), "GMV tối thiểu"),
            Money("gmv_max", Lark("GMV tối đa"), "GMV tối đa"),
            Int("views_min", Lark("Lượt xem tối thiểu"), "Lượt xem tối thiểu"),
            Pct("commission", Lark("Hoa hồng"), "Hoa hồng"),
            Text("benefit", Lark("Quyền lợi"), "Quyền lợi"),
        ]),

        new("rank_staff", null, "tbl3PAGHRsh9RKz7", "2.3.2. Cấu hình rank Nhân sự booking",
        [
            Text("rank", Lark("Rank"), "Rank"),
            Int("kpi_contacts", Lark("KPI liên hệ/tháng"), "KPI liên hệ/tháng"),
            Int("kpi_accepted", Lark("KPI nhận booking/tháng"), "KPI nhận booking/tháng"),
            Money("kpi_gmv", Lark("KPI GMV/tháng"), "KPI GMV/tháng"),
            Money("bonus", Lark("Thưởng"), "Thưởng"),
            Text("description", Lark("Mô tả"), "Mô tả"),
        ]),

        new("workspace", null, "tblktf0edBrZdC2x", "WorkSpace",
        [
            Option("folder", Lark("Folder"), "Folder"),
            Text("sheet", Lark("Sheet"), "Sheet"),
            Person("operator", Lark("Người thao tác"), "Người thao tác"),
            Text("viewer", Lark("Người xem"), "Người xem"),
            Text("description", Lark("Mô tả"), "Mô tả"),
            Text("link", "$['Link'].link", "Link", DisplayTypes.Url),
        ]),

        new("target_booking", null, "tblnZGmyWkBALCfh", "2.2.3. Mục tiêu booking",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Int("target_contacts", Lark("Mục tiêu liên hệ"), "Mục tiêu liên hệ"),
            Int("target_accepted", Lark("Mục tiêu nhận booking"), "Mục tiêu nhận booking"),
            Int("target_videos", Lark("Mục tiêu video"), "Mục tiêu video"),
            Money("target_gmv", Lark("Mục tiêu GMV"), "Mục tiêu GMV"),
            Money("actual_gmv", Lark("GMV thực tế"), "GMV thực tế"),
            Pct("completion", Lark("Tỷ lệ hoàn thành"), "Tỷ lệ hoàn thành"),
        ]),

        new("resources", null, "tblnVf2VELdsIWIS", "2.2.5.  Tài nguyên",
        [
            Text("koc", Lark("Tên KOC/KOL"), "Tên KOC/KOL"),
            Text("channel_id", Lark("ID kênh"), "ID kênh"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("category", Lark("Ngành hàng"), "Ngành hàng"),
            Int("followers", Lark("Follower"), "Follower"),
            Option("region", Lark("Khu vực"), "Khu vực"),
            Option("rank", Lark("Rank"), "Rank"),
            Money("price", Lark("Giá booking"), "Giá booking"),
            Person("staff", Lark("Nhân sự phụ trách"), "Nhân sự phụ trách"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
        ]),

        new("collab", null, "tblPg3p3MnOBxWxD", "2.2.6. Quản lý hợp tác KOL & KOC",
        [
            Text("booking_code", Lark("Mã booking"), "Mã booking"),
            Text("koc", Lark("Tên KOC"), "Tên KOC"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("product", Lark("Sản phẩm"), "Sản phẩm"),
            Person("staff", Lark("Nhân sự booking"), "Nhân sự booking"),
            Date("contact_date", Lark("Ngày liên hệ"), "Ngày liên hệ"),
            Date("sample_date", Lark("Ngày gửi mẫu"), "Ngày gửi mẫu"),
            Date("air_deadline", Lark("Deadline air"), "Deadline air"),
            Date("air_date", Lark("Ngày air"), "Ngày air"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Text("video_link", "$['Link video'].link", "Link video", DisplayTypes.Url),
        ]),

        new("kpi_booking", null, "tbllaS7DrX5HP5gO", "2.3.3. KPI nhân sự",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Int("kpi_contacts", Lark("KPI liên hệ"), "KPI liên hệ"),
            Int("kpi_accepted", Lark("KPI nhận booking"), "KPI nhận booking"),
            Int("kpi_videos", Lark("KPI video air"), "KPI video air"),
            Money("kpi_gmv", Lark("KPI GMV"), "KPI GMV"),
            Option("target_rank", Lark("Rank mục tiêu"), "Rank mục tiêu"),
        ]),

        new("rank_history", null, "tblgSdEQiCo6Yxyy", "2.2.7. Lịch sử rank KOL&KOC",
        [
            Text("koc_code", Lark("Mã KOC"), "Mã KOC"),
            Text("koc", Lark("Tên KOC"), "Tên KOC"),
            Option("month_text", Lark("Tháng"), "Tháng"),
            Option("week_text", Lark("Tuần"), "Tuần"),
            Int("rank_year", Lark("Năm"), "Năm"),
            Date("record_date", Lark("Ngày ghi nhận"), "Ngày ghi nhận"),
            Option("rank", Lark("Rank"), "Rank"),
            Money("gmv", Lark("GMV"), "GMV"),
            Int("views", Lark("Lượt xem"), "Lượt xem"),
            Int("videos", Lark("Số video"), "Số video"),
        ]),

        new("plan_booking", null, "tblTTLovezFzlLEw", "2.2.1. Plan booking",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("product", Lark("Sản phẩm"), "Sản phẩm"),
            Int("koc_needed", Lark("Số KOC cần book"), "Số KOC cần book"),
            Money("budget", Lark("Ngân sách"), "Ngân sách"),
            Money("target_gmv", Lark("Mục tiêu GMV"), "Mục tiêu GMV"),
            Person("staff", Lark("Nhân sự phụ trách"), "Nhân sự phụ trách"),
            Text("note", Lark("Ghi chú"), "Ghi chú"),
        ]),

        new("perf_booking_week", null, "tblYikrSMbK6YlhL", "2.3.1. Hiệu suất nhân sự Booking Tuần",
        [
            Option("week", Lark("Tuần"), "Tuần"),
            Date("week_start", Lark("Ngày bắt đầu tuần"), "Ngày bắt đầu tuần"),
            Option("month_text", Lark("Tháng"), "Tháng"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Int("contacts", Lark("Số liên hệ"), "Số liên hệ"),
            Int("accepted", Lark("Số nhận booking"), "Số nhận booking"),
            Int("videos_aired", Lark("Số video air"), "Số video air"),
            Money("gmv", Lark("GMV"), "GMV"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Pct("accept_rate", Lark("Tỷ lệ nhận booking"), "Tỷ lệ nhận booking"),
            Option("rank", Lark("Rank"), "Rank"),
        ]),

        new("perf_booking_month", null, "tbluXrTZqZpKx7SN", "2.3.1. Hiệu suất nhân sự Booking Tháng",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Int("contacts", Lark("Số liên hệ"), "Số liên hệ"),
            Int("accepted", Lark("Số nhận booking"), "Số nhận booking"),
            Int("videos_aired", Lark("Số video air"), "Số video air"),
            Money("gmv", Lark("GMV"), "GMV"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Pct("accept_rate", Lark("Tỷ lệ nhận booking"), "Tỷ lệ nhận booking"),
            Option("rank", Lark("Rank"), "Rank"),
        ]),

        new("customers", null, "tblGPTNuExxFkHcX", "3.1. Thông tin khách hàng",
        [
            Text("name", Lark("Tên khách hàng"), "Tên khách hàng"),
            Text("code", Lark("Mã khách hàng"), "Mã khách hàng"),
            Option("region", Lark("Khu vực"), "Khu vực"),
            Option("province", Lark("Tỉnh/Thành"), "Tỉnh/Thành"),
            Option("industry", Lark("Ngành nghề"), "Ngành nghề"),
            Option("size", Lark("Quy mô nhân sự"), "Quy mô nhân sự"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
            Bool("focus", Lark("Khách hàng trọng tâm"), "Khách hàng trọng tâm"),
            Person("owner", Lark("Nhân sự phụ trách"), "Nhân sự phụ trách"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Money("gross_profit", Lark("Lãi gộp"), "Lãi gộp"),
            Date("created_date", Lark("Ngày tạo"), "Ngày tạo"),
            Text("phone", Lark("Số điện thoại"), "Số điện thoại"),
        ]),

        new("leads", null, "tbli72TlbLxGYLZU", "3.0. Quản lý khách hàng tiềm năng",
        [
            Text("name", Lark("Tên khách hàng"), "Tên khách hàng"),
            Option("source", Lark("Nguồn"), "Nguồn"),
            Option("region", Lark("Khu vực"), "Khu vực"),
            Option("industry", Lark("Ngành nghề"), "Ngành nghề"),
            Text("need", Lark("Nhu cầu"), "Nhu cầu"),
            Option("interest", Lark("Mức độ quan tâm"), "Mức độ quan tâm"),
            Person("owner", Lark("Nhân sự phụ trách"), "Nhân sự phụ trách"),
            Date("received_date", Lark("Ngày tiếp nhận"), "Ngày tiếp nhận"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
        ]),

        new("customer_care", null, "tblqglLW2gyW3lI2", "3.3. Chăm sóc khách hàng",
        [
            Text("customer", Lark("Khách hàng"), "Khách hàng"),
            Date("care_date", Lark("Ngày chăm sóc"), "Ngày chăm sóc"),
            Option("method", Lark("Hình thức"), "Hình thức"),
            Text("content", Lark("Nội dung"), "Nội dung"),
            Option("result", Lark("Kết quả"), "Kết quả"),
            Person("staff", Lark("Nhân sự"), "Nhân sự"),
            Date("next_date", Lark("Lịch hẹn tiếp theo"), "Lịch hẹn tiếp theo"),
        ]),

        new("sales_targets", null, "tblM9TtbJTI6CLbf", "5.2. Quản lý mục tiêu bán hàng",
        [
            Int("year", Lark("Năm"), "Năm"),
            Money("target_year", Lark("Mục tiêu năm"), "Mục tiêu năm"),
            Money("target_q1", Lark("Mục tiêu Q1"), "Mục tiêu Q1"),
            Money("target_q2", Lark("Mục tiêu Q2"), "Mục tiêu Q2"),
            Money("target_q3", Lark("Mục tiêu Q3"), "Mục tiêu Q3"),
            Money("target_q4", Lark("Mục tiêu Q4"), "Mục tiêu Q4"),
            Money("revenue", Lark("Tổng doanh số"), "Tổng doanh số"),
            Pct("completion", Lark("Tỷ lệ hoàn thành"), "Tỷ lệ hoàn thành"),
        ]),

        new("sales_staff", null, "tblSspUSmAGwTxsH", "5.3. Quản lý nhân viên bán hàng",
        [
            Person("staff", Lark("Nhân viên"), "Nhân viên"),
            Int("year", Lark("Năm"), "Năm"),
            Option("region", Lark("Khu vực"), "Khu vực"),
            Money("target", Lark("Mục tiêu năm"), "Mục tiêu năm"),
            Money("revenue", Lark("Doanh số"), "Doanh số"),
            Pct("completion", Lark("Tỷ lệ hoàn thành"), "Tỷ lệ hoàn thành"),
            Int("customers", Lark("Số khách hàng"), "Số khách hàng"),
            Int("orders", Lark("Số đơn"), "Số đơn"),
        ]),

        new("routes", null, "tbltAYPHsIkwehqu", "6.1. Kế hoạch và nhật kí đi tuyến",
        [
            Date("route_date", Lark("Ngày đi tuyến"), "Ngày đi tuyến"),
            Person("staff", Lark("Nhân viên"), "Nhân viên"),
            Text("customer", Lark("Khách hàng"), "Khách hàng"),
            Option("region", Lark("Khu vực"), "Khu vực"),
            Option("purpose", Lark("Mục đích"), "Mục đích"),
            Option("kind", Lark("Loại"), "Loại"),
            Option("result", Lark("Kết quả"), "Kết quả"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Text("note", Lark("Ghi chú"), "Ghi chú"),
        ]),

        new("product_info", null, "tbliPBMB2FWwrpcE", "4.1. Thông tin sản phẩm",
        [
            Text("product", Lark("Sản phẩm"), "Sản phẩm"),
            Option("group", Lark("Nhóm sản phẩm"), "Nhóm sản phẩm"),
            Option("brand", Lark("Brand"), "Brand"),
            Text("spec", Lark("Quy cách"), "Quy cách"),
            Money("list_price", Lark("Giá niêm yết"), "Giá niêm yết"),
            Text("ai_ingredients", Lark("AI THÀNH PHẦN"), "AI thành phần"),
            Text("ai_uses", Lark("AI CÔNG DỤNG"), "AI công dụng"),
            Text("ai_usage", Lark("AI CÁCH DÙNG"), "AI cách dùng"),
            Text("ai_target", Lark("AI ĐỐI TƯỢNG SỬ DỤNG"), "AI đối tượng sử dụng"),
        ]),

        new("live_daily", null, "tblrcip3VLCkpMFb", "3.2.1. Daily Report Live",
        [
            Date("live_date", Lark("Ngày live"), "Ngày live"),
            Option("shift", Lark("Ca live"), "Ca live"),
            Person("host", Lark("Host"), "Host"),
            Person("pic", Lark("PIC"), "PIC"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("brand", Lark("Brand"), "Brand"),
            Dec("hours", Lark("Số giờ live"), "Số giờ live"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Int("orders", Lark("Số đơn"), "Số đơn"),
            Int("sku_orders", Lark("Số đơn SKU"), "Số đơn SKU"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Int("views", Lark("Lượt xem"), "Lượt xem"),
            Int("room_entries", Lark("Lượt vào phòng"), "Lượt vào phòng"),
            Pct("room_rate", Lark("Tỷ lệ vào phòng"), "Tỷ lệ vào phòng"),
            Pct("order_rate", Lark("Tỷ lệ đặt hàng"), "Tỷ lệ đặt hàng"),
            Option("pic_rating", Lark("Đánh giá từ PIC"), "Đánh giá từ PIC"),
        ]),

        new("live_ads", null, "tblwDIUTOOArg9VZ", "3.2.2. Daily Report Ads Live",
        [
            Date("report_date", Lark("Ngày"), "Ngày"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("brand", Lark("Brand"), "Brand"),
            Money("ads_cost", Lark("Chi phí ads"), "Chi phí ads"),
            Money("ads_revenue", Lark("Doanh thu ads"), "Doanh thu ads"),
            Dec("roas", Lark("ROAS"), "ROAS"),
            Int("impressions", Lark("Lượt hiển thị"), "Lượt hiển thị"),
            Int("clicks", Lark("Lượt click"), "Lượt click"),
            Pct("ctr", Lark("CTR"), "CTR"),
        ]),

        new("live_weekly", null, "tbl6HmYPqi3iGmtt", "3.2.3. Weekly Report Live",
        [
            Text("week", Lark("Tuần"), "Tuần"),
            Date("week_start", Lark("Ngày bắt đầu tuần"), "Ngày bắt đầu tuần"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Int("sessions", Lark("Số phiên"), "Số phiên"),
            Dec("hours", Lark("Số giờ live"), "Số giờ live"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Int("orders", Lark("Số đơn"), "Số đơn"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Pct("ac", Lark("%AC"), "%AC"),
        ]),

        new("live_monthly", null, "tblvcapitVuMxEnO", "3.2.4. Monthly Report",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Money("target_revenue", Lark("Mục tiêu doanh thu"), "Mục tiêu doanh thu"),
            Money("revenue", Lark("Doanh thu"), "Doanh thu"),
            Pct("completion", Lark("Tỷ lệ hoàn thành"), "Tỷ lệ hoàn thành"),
            Int("orders", Lark("Số đơn"), "Số đơn"),
            Money("cost", Lark("Chi phí"), "Chi phí"),
            Pct("ac", Lark("%AC"), "%AC"),
        ]),

        new("hosts", null, "tblP8jDKeejIRHt8", "3.1.3.  Danh sách host",
        [
            Person("host", Lark("Host"), "Host"),
            Text("code", Lark("Mã host"), "Mã host"),
            Option("platform", Lark("Nền tảng sở trường"), "Nền tảng sở trường"),
            Dec("experience", Lark("Kinh nghiệm (năm)"), "Kinh nghiệm (năm)"),
            Option("contract", Lark("Loại hợp đồng"), "Loại hợp đồng"),
            Text("phone", Lark("Số điện thoại"), "Số điện thoại"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
        ]),

        new("live_plan", null, "tblBl4F3MfNADHba", "3.3.1. Kế hoạch livestream",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Int("planned_sessions", Lark("Số phiên kế hoạch"), "Số phiên kế hoạch"),
            Int("planned_hours", Lark("Số giờ kế hoạch"), "Số giờ kế hoạch"),
            Money("target_revenue", Lark("Mục tiêu doanh thu"), "Mục tiêu doanh thu"),
            Money("budget", Lark("Ngân sách"), "Ngân sách"),
            Person("pic", Lark("PIC"), "PIC"),
            Text("note", Lark("Ghi chú"), "Ghi chú"),
        ]),

        new("kpi_live", null, "tbl1E56OSc7YASG8", "3.3.2. KPI nhân sự",
        [
            Date("month", Lark("Tháng"), "Tháng"),
            Person("host", Lark("Host"), "Host"),
            Int("kpi_hours", Lark("KPI giờ live"), "KPI giờ live"),
            Money("kpi_revenue", Lark("KPI doanh thu"), "KPI doanh thu"),
            Dec("actual_hours", Lark("Thực tế giờ live"), "Thực tế giờ live"),
            Money("actual_revenue", Lark("Thực tế doanh thu"), "Thực tế doanh thu"),
            Pct("completion", Lark("% hoàn thành"), "% hoàn thành"),
        ]),

        new("live_schedule", null, "tbl8pFmPYQMNBpCl", "3.1.1.Lịch livestream hàng tháng",
        [
            Date("live_date", Lark("Ngày live"), "Ngày live"),
            Option("shift", Lark("Ca live"), "Ca live"),
            Text("time_slot", Lark("Khung giờ"), "Khung giờ"),
            Person("host", Lark("Host"), "Host"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("room", Lark("Phòng live"), "Phòng live"),
            Option("status", Lark("Trạng thái đăng ký"), "Trạng thái đăng ký"),
        ]),

        new("banners", null, "tblnW9GblzlrItJE", "3.1.2. Lịch sử dụng banner",
        [
            Date("use_date", Lark("Ngày"), "Ngày"),
            Text("banner", Lark("Banner"), "Banner"),
            Option("brand", Lark("Brand"), "Brand"),
            Text("session", Lark("Phiên live"), "Phiên live"),
            Person("requester", Lark("Người yêu cầu"), "Người yêu cầu"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
        ]),

        new("set_deal", null, "tbl7rHTDZaMeR2P4", "3.1.4. Set deal",
        [
            Date("apply_date", Lark("Ngày áp dụng"), "Ngày áp dụng"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("product", Lark("Sản phẩm"), "Sản phẩm"),
            Money("price", Lark("Giá gốc"), "Giá gốc"),
            Money("deal_price", Lark("Giá deal"), "Giá deal"),
            Pct("discount", Lark("% giảm"), "% giảm"),
            Int("quantity", Lark("Số lượng deal"), "Số lượng deal"),
            Option("platform", Lark("Nền tảng"), "Nền tảng"),
            Person("pic", Lark("PIC"), "PIC"),
            Option("status", Lark("Trạng thái"), "Trạng thái"),
        ]),

        new("orders", "tiktok:orders", null, "tiktok / orders",
        [
            Text("order_id", "$.id", "Mã đơn"),
            Option("status", "$.status", "Trạng thái"),
            DateTime("create_time", "$.create_time", "Thời gian đặt", "epoch_s"),
            DateTime("paid_time", "$.paid_time", "Thời gian thanh toán", "epoch_s"),
            Text("user_id", "$.user_id", "Mã khách hàng"),
            Field("buyer_email", "$.buyer_email", "Email người mua", DataTypes.Text, DisplayTypes.Email, pii: true),
            Money("total_amount", "$.payment.total_amount", "Tổng thanh toán"),
            Money("sub_total", "$.payment.sub_total", "Tiền hàng"),
            Money("shipping_fee", "$.payment.shipping_fee", "Phí vận chuyển"),
            Money("seller_discount", "$.payment.seller_discount", "Giảm giá người bán"),
            Money("platform_discount", "$.payment.platform_discount", "Giảm giá sàn"),
            Option("payment_method", "$.payment_method_name", "Phương thức thanh toán"),
            Bool("is_cod", "$.is_cod", "COD"),
            Option("delivery_type", "$.delivery_type", "Hình thức giao hàng"),
            Option("shipping_provider", "$.shipping_provider", "Đơn vị vận chuyển"),
            Option("fulfillment_type", "$.fulfillment_type", "Hình thức xử lý"),
            Text("tracking_number", "$.tracking_number", "Mã vận đơn"),
            Text("warehouse_id", "$.warehouse_id", "Kho"),
        ]),

        new("live_sessions", "tiktok:live_performance", null, "tiktok / live_performance",
        [
            Text("live_id", "$.id", "Mã phiên live"),
            Text("title", "$.title", "Tên phiên live"),
            Text("username", "$.username", "Tài khoản live"),
            DateTime("start_time", "$.start_time", "Bắt đầu", "epoch_s"),
            DateTime("end_time", "$.end_time", "Kết thúc", "epoch_s"),
            Money("gmv", "$.sales_performance.gmv.amount", "GMV"),
            Money("live_24h_gmv", "$.sales_performance.24h_live_gmv.amount", "GMV 24h"),
            Money("avg_price", "$.sales_performance.avg_price.amount", "Giá bán TB"),
            Int("customers", "$.sales_performance.customers", "Khách hàng"),
            Int("items_sold", "$.sales_performance.items_sold", "Sản phẩm đã bán"),
            Int("sku_orders", "$.sales_performance.sku_orders", "Đơn SKU"),
            Int("products_added", "$.sales_performance.products_added", "Sản phẩm thêm vào live"),
            Pct("click_to_order_rate", "$.sales_performance.click_to_order_rate", "Tỷ lệ click → đơn"),
        ]),

        new("live_products", "tiktok:live_product_performance", null, "tiktok / live_product_performance",
        [
            Text("product_id", "$.id", "Mã sản phẩm"),
            Text("name", "$.name", "Sản phẩm"),
            Text("live_id", "$.live_id", "Mã phiên live"),
            Money("direct_gmv", "$.sales.direct_gmv.amount", "GMV trực tiếp"),
            Int("items_sold", "$.sales.items_sold", "Sản phẩm đã bán"),
            Int("customers", "$.sales.customers", "Khách hàng"),
            Int("sku_orders", "$.sales.sku_orders", "Đơn SKU"),
            Int("product_clicks", "$.traffic.produt_clicks", "Lượt click sản phẩm"),
            Int("impressions", "$.traffic.product_impressions", "Lượt hiển thị"),
            Int("add_to_cart", "$.traffic.add_to_cart_count", "Thêm vào giỏ"),
            Pct("ctr", "$.traffic.ctr", "CTR"),
        ]),

        new("videos", "tiktok:video_performance", null, "tiktok / video_performance",
        [
            Text("video_id", "$.id", "Mã video"),
            Text("title", "$.title", "Tiêu đề"),
            Text("username", "$.username", "KOC / Creator"),
            Text("creator_name", "$.creator.nick_name", "Tên hiển thị"),
            Date("stat_date", "$.stat_date", "Ngày thống kê"),
            DateTime("post_time", "$.video_post_time", "Ngày đăng"),
            Int("views", "$.views", "Lượt xem"),
            Int("likes", "$.likes", "Lượt thích"),
            Int("comments", "$.comments", "Bình luận"),
            Int("shares", "$.shares", "Chia sẻ"),
            Money("gmv", "$.gmv.amount", "GMV"),
            Int("items_sold", "$.items_sold", "Sản phẩm đã bán"),
            Int("sku_orders", "$.sku_orders", "Đơn SKU"),
            Int("product_clicks", "$.product_clicks", "Click sản phẩm"),
            Int("new_followers", "$.new_followers", "Người theo dõi mới"),
            Pct("ctr", "$.click_through_rate", "CTR"),
            Pct("finish_rate", "$.video_finish_rate", "Tỷ lệ xem hết"),
        ]),

        new("product_performance", "tiktok:product_performance", null, "tiktok / product_performance",
        [
            Text("product_id", "$.id", "Mã sản phẩm"),
            Date("stat_date", "$.stat_date", "Ngày thống kê"),
            Money("gmv", "$.total_performance.gmv.amount", "GMV"),
            Int("orders", "$.total_performance.orders", "Đơn hàng"),
            Int("items_sold", "$.total_performance.items_sold", "Sản phẩm đã bán"),
            Int("sku_orders", "$.total_performance.sku_orders", "Đơn SKU"),
            Int("product_clicks", "$.total_performance.product_clicks", "Click sản phẩm"),
            Int("product_impressions", "$.total_performance.product_impressions", "Lượt hiển thị"),
            Pct("ctr", "$.total_performance.ctr", "CTR"),
            Money("refunds", "$.total_performance.refunds.amount", "Hoàn tiền"),
        ]),

        new("products", "tiktok:products", null, "tiktok / products",
        [
            Text("product_id", "$.id", "Mã sản phẩm"),
            Text("title", "$.title", "Tên sản phẩm"),
            Option("status", "$.status", "Trạng thái"),
            DateTime("create_time", "$.create_time", "Ngày tạo", "epoch_s"),
            Money("price", "$.skus[0].price.tax_exclusive_price", "Giá bán"),
            Text("seller_sku", "$.skus[0].seller_sku", "SKU người bán"),
        ]),
    ];

    private static SalesModelSpec LarkModel(string dataset, string name, string? timeField,
        IReadOnlyList<ModelStep>? steps = null, IReadOnlyList<ModelOutputField>? extra = null)
    {
        var spec = Datasets.First(d => d.Key == dataset);
        var allSteps = new List<ModelStep>();
        if (timeField is not null)
        {
            allSteps.Add(Calc("year", $"YEAR(r.{timeField})", DataTypes.Integer));
            allSteps.Add(Calc("month_no", $"MONTH(r.{timeField})", DataTypes.Integer));
        }
        if (steps is not null)
            allSteps.AddRange(steps);

        var output = spec.Fields.Select(f => RoleOf(f, timeField)).ToList();
        if (timeField is not null)
            output.AddRange([Dim("year", "Năm"), Dim("month_no", "Tháng")]);
        if (extra is not null)
            output.AddRange(extra);
        return new("sal01_" + dataset, "SAL-01 · " + name, spec.NameSuffix + " (" + LarkSource + ")", [new("r", dataset)], [], allSteps, output);
    }

    private static ModelOutputField RoleOf(DatasetFieldDto field, string? timeField)
    {
        var key = "r." + field.Key;
        if (field.Key == timeField)
            return Time(key);
        if (field.DataType is DataTypes.Date or DataTypes.DateTime || field.DisplayType == DisplayTypes.Url)
            return Attr(key);
        if (field.Key == "year")
            return Dim(key);
        return field.DataType switch
        {
            DataTypes.Money or DataTypes.Integer => Sum(key),
            DataTypes.Decimal or DataTypes.Percent => Avg(key),
            _ => Dim(key),
        };
    }

    private static SalesModelSpec Model(string code, string name, string description, string dataset,
        IReadOnlyList<ModelStep> steps, IReadOnlyList<ModelOutputField> output)
        => new(code, name, description, [new("r", dataset)], [], steps, output);

    private const string KpiMonthly = "sal01_kpi_monthly";
    private const string PerfMonthly = "sal01_perf_monthly";
    private const string Content = "sal01_content";
    private const string BkDaily = "sal01_bk_daily";
    private const string BkWeekly = "sal01_bk_weekly";
    private const string BkMonthly = "sal01_bk_monthly";
    private const string Scripts = "sal01_scripts";
    private const string RankAffiliate = "sal01_rank_affiliate";
    private const string RankStaff = "sal01_rank_staff";
    private const string Workspace = "sal01_workspace";
    private const string TargetBooking = "sal01_target_booking";
    private const string Resources = "sal01_resources";
    private const string Collab = "sal01_collab";
    private const string KpiBooking = "sal01_kpi_booking";
    private const string RankHistory = "sal01_rank_history";
    private const string PlanBooking = "sal01_plan_booking";
    private const string PerfBookingWeek = "sal01_perf_booking_week";
    private const string PerfBookingMonth = "sal01_perf_booking_month";
    private const string Customers = "sal01_customers";
    private const string Leads = "sal01_leads";
    private const string CustomerCare = "sal01_customer_care";
    private const string SalesTargets = "sal01_sales_targets";
    private const string SalesStaff = "sal01_sales_staff";
    private const string Routes = "sal01_routes";
    private const string ProductInfo = "sal01_product_info";
    private const string LiveDaily = "sal01_live_daily";
    private const string LiveAds = "sal01_live_ads";
    private const string LiveWeekly = "sal01_live_weekly";
    private const string LiveMonthly = "sal01_live_monthly";
    private const string Hosts = "sal01_hosts";
    private const string LivePlan = "sal01_live_plan";
    private const string KpiLive = "sal01_kpi_live";
    private const string LiveSchedule = "sal01_live_schedule";
    private const string Banners = "sal01_banners";
    private const string SetDeal = "sal01_set_deal";

    private const string OrdersModel = "sal01_orders";
    private const string LiveModel = "sal01_live_sessions";
    private const string VideosModel = "sal01_videos";
    private const string ProductsModel = "sal01_products";

    public static IReadOnlyList<SalesModelSpec> Models { get; } =
    [
        LarkModel("kpi_monthly", "KPI hàng tháng", "set_date"),
        LarkModel("perf_monthly", "Hiệu suất nhân sự tháng", "month"),
        LarkModel("content", "Quản lý Content_Media", "deadline_content"),
        LarkModel("bk_daily", "Báo cáo booking daily", "report_date",
        [
            Calc("accept_rate", "RATIO(r.accepted, r.contacts)", DataTypes.Percent),
            Calc("return_rate", "RATIO(r.returns, r.sold)", DataTypes.Percent),
            Calc("video_return_rate", "RATIO(r.videos_returned, r.accepted)", DataTypes.Percent),
        ],
        [Avg("accept_rate", "Tỷ lệ nhận booking"), Avg("return_rate", "Tỷ lệ hàng hoàn"), Avg("video_return_rate", "Tỷ lệ trả video")]),
        LarkModel("bk_weekly", "Báo cáo booking weekly", "week_start"),
        LarkModel("bk_monthly", "Báo cáo booking monthly", "month"),
        LarkModel("scripts", "Kịch bản Booking", null),
        LarkModel("rank_affiliate", "Cấu hình rank Affiliate", null),
        LarkModel("rank_staff", "Cấu hình rank nhân sự booking", null),
        LarkModel("workspace", "WorkSpace", null),
        LarkModel("target_booking", "Mục tiêu booking", "month"),
        LarkModel("resources", "Tài nguyên KOC/KOL", null),
        LarkModel("collab", "Hợp tác KOL & KOC", "contact_date"),
        LarkModel("kpi_booking", "KPI nhân sự booking", "month"),
        LarkModel("rank_history", "Lịch sử rank KOL&KOC", "record_date"),
        LarkModel("plan_booking", "Plan booking", "month"),
        LarkModel("perf_booking_week", "Hiệu suất nhân sự Booking tuần", "week_start"),
        LarkModel("perf_booking_month", "Hiệu suất nhân sự Booking tháng", "month"),
        LarkModel("customers", "Thông tin khách hàng", "created_date"),
        LarkModel("leads", "Khách hàng tiềm năng", "received_date"),
        LarkModel("customer_care", "Chăm sóc khách hàng", "care_date"),
        LarkModel("sales_targets", "Mục tiêu bán hàng", null),
        LarkModel("sales_staff", "Nhân viên bán hàng", null),
        LarkModel("routes", "Kế hoạch và nhật kí đi tuyến", "route_date",
        [
            Calc("trip", "IF(r.kind = 'Nhật kí', 1, 0)", DataTypes.Integer),
            Calc("success", "IF(r.result = 'Thành công', 1, 0)", DataTypes.Integer),
        ],
        [Sum("trip", "Số chuyến đã đi"), Sum("success", "Số chuyến thành công")]),
        LarkModel("product_info", "Thông tin sản phẩm", null),
        LarkModel("live_daily", "Daily Report Live", "live_date",
        [
            Calc("cost_per_order", "RATIO(r.cost, r.orders)", DataTypes.Money),
            Calc("ac_rate", "RATIO(r.cost, r.revenue)", DataTypes.Percent),
        ],
        [Avg("cost_per_order", "Chi phí/đơn hàng"), Avg("ac_rate", "%AC")]),
        LarkModel("live_ads", "Daily Report Ads Live", "report_date"),
        LarkModel("live_weekly", "Weekly Report Live", "week_start"),
        LarkModel("live_monthly", "Monthly Report Live", "month"),
        LarkModel("hosts", "Danh sách host", null),
        LarkModel("live_plan", "Kế hoạch livestream", "month"),
        LarkModel("kpi_live", "KPI nhân sự livestream", "month"),
        LarkModel("live_schedule", "Lịch livestream hàng tháng", "live_date"),
        LarkModel("banners", "Lịch sử dụng banner", "use_date"),
        LarkModel("set_deal", "Set deal", "apply_date"),

        Model(OrdersModel, "SAL-01 · Đơn hàng TikTok", "Đơn hàng TikTok Shop (dữ liệu đẩy qua API)", "orders",
            [Calc("cod_label", "IF(r.is_cod, 'COD', 'Trả trước')", DataTypes.Text)],
            [
                Time("r.create_time"), Id("r.order_id"), Dim("r.status"), Id("r.user_id"),
                Dim("r.payment_method"), Dim("cod_label", "Hình thức thanh toán"), Dim("r.delivery_type"),
                Dim("r.shipping_provider"), Dim("r.fulfillment_type"), Attr("r.tracking_number"),
                Sum("r.total_amount"), Sum("r.sub_total"), Sum("r.shipping_fee"),
                Sum("r.seller_discount"), Sum("r.platform_discount"),
            ]),

        Model(LiveModel, "SAL-01 · Phiên livestream TikTok", "Hiệu quả từng phiên live TikTok (dữ liệu đẩy qua API)", "live_sessions",
            [Calc("year", "YEAR(r.start_time)", DataTypes.Integer), Calc("month_no", "MONTH(r.start_time)", DataTypes.Integer)],
            [
                Time("r.start_time"), Attr("r.end_time"), Id("r.live_id"), Dim("r.title"), Dim("r.username"),
                Dim("year", "Năm"), Dim("month_no", "Tháng"),
                Sum("r.gmv"), Sum("r.live_24h_gmv"), Avg("r.avg_price"), Sum("r.customers"), Sum("r.items_sold"),
                Sum("r.sku_orders"), Sum("r.products_added"), Avg("r.click_to_order_rate"),
            ]),

        Model(VideosModel, "SAL-01 · Video / KOC TikTok", "Hiệu quả video TikTok theo ngày (dữ liệu đẩy qua API)", "videos",
            [
                Calc("year", "YEAR(r.stat_date)", DataTypes.Integer), Calc("month_no", "MONTH(r.stat_date)", DataTypes.Integer),
                Calc("engagement", "COALESCE(r.likes, 0) + COALESCE(r.comments, 0) + COALESCE(r.shares, 0)", DataTypes.Integer),
            ],
            [
                Time("r.stat_date"), Attr("r.post_time"), Id("r.video_id"), Dim("r.title"), Dim("r.username"),
                Dim("r.creator_name"), Dim("year", "Năm"), Dim("month_no", "Tháng"),
                Sum("r.views"), Sum("r.likes"), Sum("r.comments"), Sum("r.shares"),
                Sum("engagement", "Tương tác"), Sum("r.gmv"), Sum("r.items_sold"), Sum("r.sku_orders"),
                Sum("r.product_clicks"), Sum("r.new_followers"), Avg("r.ctr"), Avg("r.finish_rate"),
            ]),

        Model(ProductsModel, "SAL-01 · Sản phẩm TikTok", "Danh sách sản phẩm TikTok Shop (dữ liệu đẩy qua API)", "products",
            [Where("r.title != ''")],
            [Id("r.product_id"), Dim("r.title"), Dim("r.status"), Avg("r.price"), Attr("r.seller_sku"), Time("r.create_time")]),
    ];

    private static SalesWidgetSpec Kpi(string code, string title, string model, QuerySpec query,
        string format = MoneyFmt, bool higherIsBetter = true)
        => new(code, title, WidgetTypes.Kpi, model, query, new { title, numberFormat = format, higherIsBetter });

    private static SalesWidgetSpec Table(string code, string title, string model, QuerySpec query)
        => new(code, title, WidgetTypes.Table, model, query, new { title });

    private static SalesWidgetSpec Chart(string type, string code, string title, string model, QuerySpec query, object? visual = null)
        => new(code, title, type, model, query, visual ?? new { title, legend = "bottom" });

    private static SalesWidgetSpec Ranking(string code, string title, string model, string dimension, QueryMeasure measure,
        string format = MoneyFmt)
        => Chart(WidgetTypes.Bar, code, title, model, Agg([D(dimension)], [measure], [Desc(measure.Key ?? measure.Field)], limit: 10),
            new { title, legend = "none", horizontal = true, numberFormat = format });

    private static SalesWidgetSpec Pie(string code, string title, string model, string dimension, QueryMeasure measure, string format = Number)
        => Chart(WidgetTypes.Pie, code, title, model, Agg([D(dimension)], [measure], [Desc(measure.Key ?? measure.Field)]),
            new { title, legend = "right", donut = false, numberFormat = format, showPercent = true });

    private static QueryMeasure Count(string field, string key) => M(field, "count", key);

    private static readonly string[] KpiColumns =
        ["r.set_date", "r.leader", "r.staff", "r.revenue", "r.ac", "r.videos", "r.extra_task", "r.growth", "r.confirmed"];

    private static readonly string[] PerfColumns =
        ["r.month", "r.staff", "r.kpi_revenue", "r.revenue", "r.completion", "r.videos", "r.ac", "r.rating"];

    private static readonly string[] BookingColumns =
        ["r.staff", "r.contacts", "r.accepted", "r.videos_returned", "r.sold", "r.revenue", "r.cost", "r.returns"];

    private static readonly string[] PerfBookingColumns =
        ["r.staff", "r.contacts", "r.accepted", "r.videos_aired", "r.gmv", "r.cost", "r.accept_rate", "r.rank"];

    private static readonly string[] RouteColumns =
        ["r.route_date", "r.staff", "r.customer", "r.region", "r.purpose", "r.result", "r.cost", "r.note"];

    private static readonly (string Key, string Team)[] TeamTabs =
        [("tiktok", "Team TikTok"), ("shopee", "Team Shopee"), ("facebook", "Team FaceBook"), ("zalo", "Team ZaloOA")];

    private static IReadOnlyList<SalesWidgetSpec> RawWidgets { get; } =
    [
        .. TeamTabs.Select(t => Table($"sal01_tbl_kpi_{t.Key}", $"KPI nhân sự theo tháng — {t.Team}", KpiMonthly,
            Rows(KpiColumns, Desc("r.set_date"), Eq("r.team", t.Team)))),
        .. TeamTabs.Select(t => Table($"sal01_tbl_perf_{t.Key}", $"Hiệu suất nhân sự — {t.Team}", PerfMonthly,
            Rows(PerfColumns, Desc("r.month"), Eq("r.team", t.Team)))),

        Table("sal01_tbl_content", "Quản lý Content_Media", Content, Rows(
        [
            "r.code", "r.topic", "r.channel", "r.manager", "r.pic", "r.reviewer", "r.media_staff",
            "r.deadline_content", "r.deadline_media", "r.status", "r.brief_link", "r.content_link", "r.note",
        ], Desc("r.deadline_content"))),

        Table("sal01_tbl_bk_weekly", "Báo cáo Booking Weekly", BkWeekly,
            Rows(["r.week", "r.week_start", "r.platform", "r.brand", "r.target_revenue", .. BookingColumns], Desc("r.week_start"))),
        Table("sal01_tbl_bk_daily", "Báo cáo Booking Daily", BkDaily,
            Rows(["r.report_date", "r.platform", "r.brand", .. BookingColumns], Desc("r.report_date"))),
        Table("sal01_tbl_bk_monthly", "Báo cáo Booking Monthly", BkMonthly,
            Rows(["r.month", "r.target_revenue", .. BookingColumns], Desc("r.month"))),
        Kpi("sal01_kpi_bk_contacts", "Tổng số lượng liên hệ trong tháng", BkDaily, KpiQuery(M("r.contacts"), compareOn: "r.report_date"), Number),
        Kpi("sal01_kpi_bk_sold", "Tổng lượt bán thực tế trong tháng", VideosModel, KpiQuery(M("r.items_sold"), compareOn: "r.stat_date"), Number),
        Kpi("sal01_kpi_bk_cost", "Tổng chi trong tháng", BkDaily, KpiQuery(M("r.cost"), compareOn: "r.report_date"), higherIsBetter: false),
        Kpi("sal01_kpi_bk_accept_rate", "Tỷ lệ nhận booking", BkDaily, KpiQuery(M("accept_rate", "avg"), compareOn: "r.report_date"), Percent),
        Kpi("sal01_kpi_bk_revenue", "Tổng doanh thu thực trong tháng", VideosModel, KpiQuery(M("r.gmv"), compareOn: "r.stat_date")),
        Kpi("sal01_kpi_bk_return_rate", "Tỷ lệ hàng hoàn trong tháng", BkDaily, KpiQuery(M("return_rate", "avg"), compareOn: "r.report_date"), Percent, higherIsBetter: false),
        Kpi("sal01_kpi_bk_video_rate", "Tỷ lệ trả video trong tháng", BkDaily, KpiQuery(M("video_return_rate", "avg"), compareOn: "r.report_date"), Percent),
        Chart(WidgetTypes.Combo, "sal01_combo_bk_revenue_sold", "Doanh thu & Lượt bán theo thời gian", VideosModel,
            Agg([D("r.stat_date", "day")], [M("r.gmv"), M("r.items_sold")], [Asc("r.stat_date")]),
            new { title = "Doanh thu & Lượt bán theo thời gian", legend = "bottom", secondaryAxis = true, numberFormat = MoneyFmt }),
        Chart(WidgetTypes.Area, "sal01_area_bk_accept_rate", "Tỷ lệ nhận Booking theo thời gian", BkDaily,
            Agg([D("r.report_date", "week")], [M("accept_rate", "avg")], [Asc("r.report_date")]),
            new { title = "Tỷ lệ nhận Booking theo thời gian", legend = "none", smooth = true, numberFormat = Percent }),
        Chart(WidgetTypes.Area, "sal01_area_bk_return_rate", "Tỷ lệ hàng hoàn theo thời gian", BkDaily,
            Agg([D("r.report_date", "week")], [M("return_rate", "avg")], [Asc("r.report_date")]),
            new { title = "Tỷ lệ hàng hoàn theo thời gian", legend = "none", smooth = true, numberFormat = Percent }),
        Ranking("sal01_rank_bk_gmv_staff", "Tổng GMV theo nhân sự", BkDaily, "r.staff", M("r.revenue")),
        Ranking("sal01_rank_bk_contacts_staff", "Số lượng LH theo nhân sự", BkDaily, "r.staff", M("r.contacts"), Number),
        Ranking("sal01_rank_bk_accepted_staff", "Số lượng nhận Booking theo nhân sự", BkDaily, "r.staff", M("r.accepted"), Number),
        new("sal01_pivot_bk_staff_platform", "Doanh thu theo nhân sự và nền tảng", WidgetTypes.Pivot, BkDaily,
            Agg([D("r.staff")], [M("r.revenue")], [Desc("r.revenue")], breakdown: new() { Field = "r.platform", Top = 10 }),
            new { title = "Doanh thu theo nhân sự và nền tảng", numberFormat = MoneyFmt }),
        Chart(WidgetTypes.Bar, "sal01_bar_bk_cost_staff_month", "Chi phí booking của từng nhân sự theo thời gian", BkDaily,
            Agg([D("r.report_date", "month")], [M("r.cost")], [Asc("r.report_date")], breakdown: new() { Field = "r.staff" }),
            new { title = "Chi phí booking của từng nhân sự theo thời gian", legend = "bottom", numberFormat = MoneyFmt }),

        Table("sal01_tbl_scripts", "Kịch bản Booking", Scripts,
            Rows(["r.name", "r.platform", "r.category", "r.description", "r.owner", "r.link"], Asc("r.name"))),
        Table("sal01_tbl_rank_affiliate", "Cấu hình rank Affiliate", RankAffiliate,
            Rows(["r.rank", "r.gmv_min", "r.gmv_max", "r.views_min", "r.commission", "r.benefit"], Asc("r.gmv_min"))),
        Table("sal01_tbl_rank_staff", "Cấu hình rank nhân sự Booking", RankStaff,
            Rows(["r.rank", "r.kpi_contacts", "r.kpi_accepted", "r.kpi_gmv", "r.bonus", "r.description"], Asc("r.rank"))),
        Table("sal01_tbl_workspace", "Workspace", Workspace,
            Rows(["r.folder", "r.sheet", "r.operator", "r.viewer", "r.description", "r.link"], Asc("r.folder"))),

        Table("sal01_tbl_target_booking", "Mục tiêu Booking", TargetBooking, Rows(
            ["r.month", "r.staff", "r.platform", "r.target_contacts", "r.target_accepted", "r.target_videos", "r.target_gmv", "r.actual_gmv", "r.completion"],
            Desc("r.month"))),
        Table("sal01_tbl_resources", "Tài nguyên KOC/KOL", Resources, Rows(
            ["r.koc", "r.channel_id", "r.platform", "r.category", "r.followers", "r.region", "r.rank", "r.price", "r.staff", "r.status"],
            Desc("r.followers"))),
        Table("sal01_tbl_collab", "Tiến độ Booking", Collab, Rows(
            ["r.booking_code", "r.koc", "r.brand", "r.product", "r.staff", "r.contact_date", "r.sample_date", "r.air_deadline", "r.air_date", "r.status", "r.cost", "r.video_link"],
            Desc("r.contact_date"))),
        Table("sal01_tbl_kpi_booking", "Phân bổ Booking (KPI nhân sự)", KpiBooking, Rows(
            ["r.month", "r.staff", "r.kpi_contacts", "r.kpi_accepted", "r.kpi_videos", "r.kpi_gmv", "r.target_rank"], Desc("r.month"))),
        Table("sal01_tbl_rank_history", "Rank KOC/KOL", RankHistory, Rows(
            ["r.record_date", "r.month_text", "r.week_text", "r.koc_code", "r.koc", "r.rank", "r.gmv", "r.views", "r.videos"], Desc("r.record_date"))),
        Table("sal01_tbl_plan_booking", "Plan Booking", PlanBooking, Rows(
            ["r.month", "r.brand", "r.platform", "r.product", "r.koc_needed", "r.budget", "r.target_gmv", "r.staff", "r.note"], Desc("r.month"))),
        Table("sal01_tbl_air_videos", "Tiến độ air video", VideosModel, Rows(
            ["r.post_time", "r.title", "r.username", "r.views", "r.likes", "r.comments", "r.gmv", "r.items_sold"], Desc("r.post_time"))),
        Table("sal01_tbl_perf_booking_week", "Hiệu suất nhân sự Booking tuần", PerfBookingWeek,
            Rows(["r.week", "r.week_start", "r.month_text", .. PerfBookingColumns], Desc("r.week_start"))),
        Table("sal01_tbl_perf_booking_month", "Hiệu suất nhân sự Booking tháng", PerfBookingMonth,
            Rows(["r.month", .. PerfBookingColumns], Desc("r.month"))),

        Kpi("sal01_kpi_customers_total", "Tổng khách hàng", Customers, KpiQuery(Count("r.code", "customers")), Number),
        Kpi("sal01_kpi_customers_active", "Khách hợp tác", Customers, KpiQuery(Count("r.code", "customers"), null, null, Eq("r.status", "Đang hợp tác")), Number),
        Kpi("sal01_kpi_customers_focus", "Khách hàng trọng tâm", Customers, KpiQuery(Count("r.code", "customers"), null, null, Eq("r.focus", true)), Number),
        Kpi("sal01_kpi_customers_closed", "Khách hàng chốt", Customers, KpiQuery(Count("r.code", "customers"), null, null, Eq("r.status", "Đã chốt")), Number),
        Pie("sal01_pie_customers_region", "Phân bố khách hàng theo khu vực", Customers, "r.region", Count("r.code", "customers")),
        Pie("sal01_pie_customers_status", "Thống kê trạng thái khách hàng", Customers, "r.status", Count("r.code", "customers")),
        Pie("sal01_pie_customers_industry", "Phân bố ngành nghề", Customers, "r.industry", Count("r.code", "customers")),
        Pie("sal01_pie_customers_size", "Phân bố theo quy mô nhân sự", Customers, "r.size", Count("r.code", "customers")),
        Chart(WidgetTypes.Bar, "sal01_bar_customers_profit", "Phân tích lãi gộp", Customers,
            Agg([D("r.name")], [M("r.revenue"), M("r.gross_profit")], [Desc("r.revenue")], limit: 10),
            new { title = "Phân tích lãi gộp", legend = "bottom", numberFormat = MoneyFmt }),

        Table("sal01_tbl_sales_staff", "Quản lý nhân viên bán hàng", SalesStaff, Rows(
            ["r.staff", "r.year", "r.region", "r.target", "r.revenue", "r.completion", "r.customers", "r.orders"], Desc("r.revenue"))),
        Table("sal01_tbl_sales_targets", "Quản lý mục tiêu bán hàng", SalesTargets, Rows(
            ["r.year", "r.target_year", "r.target_q1", "r.target_q2", "r.target_q3", "r.target_q4", "r.revenue", "r.completion"], Desc("r.year"))),

        Table("sal01_tbl_products", "Danh sách sản phẩm", ProductsModel, Rows(
            ["r.title", "r.status", "r.price", "r.seller_sku", "r.product_id", "r.create_time"], Desc("r.create_time"))),

        Table("sal01_tbl_customers", "Danh sách khách hàng", Customers, Rows(
            ["r.code", "r.name", "r.region", "r.province", "r.industry", "r.size", "r.status", "r.focus", "r.owner", "r.revenue", "r.phone"],
            Asc("r.code"))),
        Table("sal01_tbl_leads", "Khách hàng tiềm năng", Leads, Rows(
            ["r.received_date", "r.name", "r.source", "r.region", "r.industry", "r.need", "r.interest", "r.owner", "r.status"],
            Desc("r.received_date"))),
        Table("sal01_tbl_customer_care", "Chăm sóc khách hàng", CustomerCare, Rows(
            ["r.care_date", "r.customer", "r.method", "r.content", "r.result", "r.staff", "r.next_date"], Desc("r.care_date"))),

        Table("sal01_tbl_orders", "Chi tiết đơn hàng", OrdersModel, Rows(
        [
            "r.create_time", "r.order_id", "r.status", "r.payment_method", "cod_label", "r.delivery_type",
            "r.shipping_provider", "r.total_amount", "r.shipping_fee", "r.seller_discount", "r.tracking_number",
        ], Desc("r.create_time"))),

        Kpi("sal01_kpi_routes_trips", "Tổng số chuyến đi tuyến trong tháng", Routes, KpiQuery(M("trip"), compareOn: "r.route_date"), Number),
        Chart(WidgetTypes.Bar, "sal01_bar_routes_staff", "Số chuyến đi tuyến theo nhân viên", Routes,
            Agg([D("r.staff")], [M("trip")], [Desc("trip")]),
            new { title = "Số chuyến đi tuyến theo nhân viên", legend = "none", numberFormat = Number }),
        Chart(WidgetTypes.Bar, "sal01_bar_routes_month", "Số chuyến đi tuyến theo tháng", Routes,
            Agg([D("r.route_date", "month")], [M("trip")], [Asc("r.route_date")]),
            new { title = "Số chuyến đi tuyến theo tháng", legend = "none", numberFormat = Number }),
        Chart(WidgetTypes.Gauge, "sal01_gauge_routes_success", "Số chuyến đi tuyến thành công", Routes,
            KpiQuery(M("success"), M("trip")),
            new { title = "Số chuyến đi tuyến thành công", numberFormat = Number }),
        Table("sal01_tbl_routes_plan", "Kế hoạch đi tuyến", Routes,
            Rows(RouteColumns, Asc("r.route_date"), Eq("r.kind", "Kế hoạch"))),
        Table("sal01_tbl_routes_log", "Nhật kí đi tuyến", Routes,
            Rows(RouteColumns, Desc("r.route_date"), Eq("r.kind", "Nhật kí"))),

        Table("sal01_tbl_product_info", "Thông tin sản phẩm", ProductInfo, Rows(
            ["r.product", "r.group", "r.brand", "r.spec", "r.list_price", "r.ai_ingredients", "r.ai_uses", "r.ai_usage", "r.ai_target"],
            Asc("r.product"))),

        Kpi("sal01_kpi_live_gmv", "GMV", LiveModel, KpiQuery(M("r.gmv"), compareOn: "r.start_time")),
        Chart(WidgetTypes.Line, "sal01_line_live_gmv_daily", "GMV từng ngày trong tuần", LiveModel,
            Agg([D("r.start_time", "day")], [M("r.gmv")], [Asc("r.start_time")]),
            new { title = "GMV từng ngày trong tuần", legend = "none", smooth = true, numberFormat = MoneyFmt }),
        Kpi("sal01_kpi_live_gmv_24h", "GMV 24h sau live", LiveModel, KpiQuery(M("r.live_24h_gmv"), compareOn: "r.start_time")),
        Chart(WidgetTypes.Line, "sal01_line_live_gmv_month", "GMV theo tháng", LiveModel,
            Agg([D("r.start_time", "month")], [M("r.gmv")], [Asc("r.start_time")]),
            new { title = "GMV theo tháng", legend = "none", smooth = true, numberFormat = MoneyFmt }),
        Kpi("sal01_kpi_live_orders", "Đơn hàng", LiveModel, KpiQuery(M("r.sku_orders"), compareOn: "r.start_time"), Number),
        Chart(WidgetTypes.Line, "sal01_line_live_orders_daily", "Số đơn từng ngày trong tuần", LiveModel,
            Agg([D("r.start_time", "day")], [M("r.sku_orders")], [Asc("r.start_time")]),
            new { title = "Số đơn từng ngày trong tuần", legend = "none", smooth = true, numberFormat = Number }),
        Kpi("sal01_kpi_live_items", "Sản phẩm đã bán", LiveModel, KpiQuery(M("r.items_sold"), compareOn: "r.start_time"), Number),
        Chart(WidgetTypes.Line, "sal01_line_live_orders_month", "Số đơn hàng theo tháng", LiveModel,
            Agg([D("r.start_time", "month")], [M("r.sku_orders")], [Asc("r.start_time")]),
            new { title = "Số đơn hàng theo tháng", legend = "none", smooth = true, numberFormat = Number }),
        Kpi("sal01_kpi_live_order_rate", "Tỷ lệ đặt đơn hàng của live", LiveModel, KpiQuery(M("r.click_to_order_rate", "avg"), compareOn: "r.start_time"), Percent),
        Kpi("sal01_kpi_live_aov", "AOV", LiveModel, KpiQuery(M("r.avg_price", "avg"), compareOn: "r.start_time"), "money:VND"),
        Kpi("sal01_kpi_live_cost", "Chi phí", LiveDaily, KpiQuery(M("r.cost"), compareOn: "r.live_date"), higherIsBetter: false),
        Kpi("sal01_kpi_live_room_rate", "Tỷ lệ vào phòng", LiveDaily, KpiQuery(M("r.room_rate", "avg"), compareOn: "r.live_date"), Percent),
        Pie("sal01_pie_live_shift", "GMV theo ca live", LiveDaily, "r.shift", M("r.revenue"), MoneyFmt),
        Pie("sal01_pie_live_rating", "Đánh giá từ PIC", LiveDaily, "r.pic_rating", Count("r.pic_rating", "sessions")),
        Ranking("sal01_rank_live_hours", "Xếp hạng nhân sự theo số giờ live", LiveDaily, "r.host", M("r.hours"), "number:1"),
        Ranking("sal01_rank_live_order_rate", "Xếp hạng nhân sự theo tỷ lệ đặt hàng", LiveDaily, "r.host", M("r.order_rate", "avg"), Percent),
        Ranking("sal01_rank_live_revenue", "Xếp hạng nhân sự theo doanh số live", LiveDaily, "r.host", M("r.revenue")),
        Kpi("sal01_kpi_live_revenue_all", "Doanh thu", LiveDaily, KpiQuery(M("r.revenue"), compareOn: "r.live_date")),
        Kpi("sal01_kpi_live_cost_per_order", "Chi phí/đơn hàng", LiveDaily, KpiQuery(M("cost_per_order", "avg"), compareOn: "r.live_date"), "money:VND", higherIsBetter: false),
        Kpi("sal01_kpi_live_ads_cost", "Chi phí ads", LiveAds, KpiQuery(M("r.ads_cost"), compareOn: "r.report_date"), higherIsBetter: false),
        Kpi("sal01_kpi_live_ac", "%AC", LiveDaily, KpiQuery(M("ac_rate", "avg"), compareOn: "r.live_date"), Percent, higherIsBetter: false),
        Chart(WidgetTypes.Bar, "sal01_bar_live_platform_cost_revenue", "Chi phí & Doanh thu theo nền tảng", LiveDaily,
            Agg([D("r.platform")], [M("r.revenue"), M("r.cost")], [Desc("r.revenue")]),
            new { title = "Chi phí & Doanh thu theo nền tảng", legend = "bottom", numberFormat = MoneyFmt }),
        Chart(WidgetTypes.Bar, "sal01_bar_live_platform_sku", "Số đơn SKU theo nền tảng", LiveDaily,
            Agg([D("r.platform")], [M("r.sku_orders")], [Desc("r.sku_orders")]),
            new { title = "Số đơn SKU theo nền tảng", legend = "none", numberFormat = Number }),
        Chart(WidgetTypes.Area, "sal01_area_live_revenue_cost", "Doanh thu & Chi phí theo thời gian", LiveDaily,
            Agg([D("r.live_date", "week")], [M("r.revenue"), M("r.cost")], [Asc("r.live_date")]),
            new { title = "Doanh thu & Chi phí theo thời gian", legend = "bottom", smooth = true, numberFormat = MoneyFmt }),
        Chart(WidgetTypes.Area, "sal01_area_live_orders", "Đơn hàng theo thời gian", LiveDaily,
            Agg([D("r.live_date", "week")], [M("r.orders")], [Asc("r.live_date")]),
            new { title = "Đơn hàng theo thời gian", legend = "none", smooth = true, numberFormat = Number }),

        Table("sal01_tbl_hosts", "Danh sách Host", Hosts, Rows(
            ["r.code", "r.host", "r.platform", "r.experience", "r.contract", "r.phone", "r.status"], Asc("r.code"))),
        Table("sal01_tbl_live_plan", "Kế hoạch livestream", LivePlan, Rows(
            ["r.month", "r.brand", "r.platform", "r.planned_sessions", "r.planned_hours", "r.target_revenue", "r.budget", "r.pic", "r.note"],
            Desc("r.month"))),
        Table("sal01_tbl_kpi_live", "KPI nhân sự", KpiLive, Rows(
            ["r.month", "r.host", "r.kpi_hours", "r.actual_hours", "r.kpi_revenue", "r.actual_revenue", "r.completion"], Desc("r.month"))),
        Table("sal01_tbl_live_schedule", "Lịch livestream hàng tháng (Host đăng ký)", LiveSchedule, Rows(
            ["r.live_date", "r.shift", "r.time_slot", "r.host", "r.platform", "r.brand", "r.room", "r.status"], Asc("r.live_date"))),
        Table("sal01_tbl_banners", "Lịch sử dụng banner", Banners, Rows(
            ["r.use_date", "r.banner", "r.brand", "r.session", "r.requester", "r.status"], Desc("r.use_date"))),
        Table("sal01_tbl_live_sessions", "Daily Report Live", LiveModel, Rows(
            ["r.start_time", "r.end_time", "r.title", "r.username", "r.gmv", "r.items_sold", "r.customers", "r.sku_orders", "r.click_to_order_rate"],
            Desc("r.start_time"))),
        Table("sal01_tbl_live_ads", "Daily Report Ads Live", LiveAds, Rows(
            ["r.report_date", "r.platform", "r.brand", "r.ads_cost", "r.ads_revenue", "r.roas", "r.impressions", "r.clicks", "r.ctr"],
            Desc("r.report_date"))),
        Table("sal01_tbl_live_weekly", "Weekly Report Live", LiveWeekly, Rows(
            ["r.week", "r.week_start", "r.platform", "r.sessions", "r.hours", "r.revenue", "r.orders", "r.cost", "r.ac"], Desc("r.week_start"))),
        Table("sal01_tbl_live_monthly", "Monthly Report Live", LiveMonthly, Rows(
            ["r.month", "r.platform", "r.target_revenue", "r.revenue", "r.completion", "r.orders", "r.cost", "r.ac"], Desc("r.month"))),
        Table("sal01_tbl_set_deal", "Set deal", SetDeal, Rows(
            ["r.apply_date", "r.brand", "r.product", "r.price", "r.deal_price", "r.discount", "r.quantity", "r.platform", "r.pic", "r.status"],
            Desc("r.apply_date"))),
    ];

    public static IReadOnlyList<SalesWidgetSpec> Widgets { get; } =
        RawWidgets.Select(w => w with { Visual = WithSourceNote(w.Visual, SourceNote(w.ModelCode)) }).ToList();

    public static string SourceNote(string modelCode)
    {
        var model = Models.First(m => m.Code == modelCode);
        var sources = model.Sources
            .Select(s => Datasets.First(d => d.Key == s.Dataset))
            .Select(d => d.Code is null ? $"{LarkSource} › {d.NameSuffix}" : TikTokLabels.GetValueOrDefault(d.Key, d.NameSuffix));
        return "Dữ liệu lấy từ " + string.Join(" + ", sources);
    }

    private static JsonObject WithSourceNote(object? visual, string note)
    {
        var node = visual is null ? new JsonObject() : JsonSerializer.SerializeToNode(visual)!.AsObject();
        node["sourceNote"] ??= note;
        return node;
    }

    public const string PageKpi = "sal01-quan-ly-kpi";
    public const string PageContent = "sal01-quan-ly-content-media";
    public const string PageBookingReport = "sal01-dashboard-bao-cao";
    public const string PageBookingWorkspace = "sal01-workspace-booking";
    public const string PageBookingProcess = "sal01-quy-trinh-booking";
    public const string PageRankKoc = "sal01-rank-koc";
    public const string PageBookingKpi = "sal01-kpi-hieu-suat-booking";
    public const string PageCustomerAnalysis = "sal01-phan-tich-khach-hang";
    public const string PageTargets = "sal01-quan-ly-muc-tieu-kinh-doanh";
    public const string PageProducts = "sal01-quan-ly-san-pham";
    public const string PageCustomers = "sal01-quan-ly-khach-hang";
    public const string PageOrders = "sal01-quan-ly-don-dat-hang";
    public const string PageRoutes = "sal01-theo-doi-di-tuyen";
    public const string PageProductInfo = "sal01-thong-tin-san-pham";
    public const string PageLiveDashboard = "sal01-dashboard-livestream";
    public const string PageLiveWorkspace = "sal01-workspace-livestream";

    private static SalesItemSpec[] KpiRow(int y, int width, string? parent, string? tab, params string[] widgets)
    {
        var items = new SalesItemSpec[widgets.Length];
        for (var i = 0; i < widgets.Length; i++)
            items[i] = Widget(widgets[i], i * width, y, width, 3, parent, tab);
        return items;
    }

    private static readonly string[] StaffFields = ["r.staff", "r.host", "r.pic", "r.owner", "r.operator"];
    private static readonly string[] YearFields = ["year", "r.year"];
    private static readonly string[] MonthFields = ["month_no"];

    private static SalesFilterSpec Staff(string model, string field = "r.staff", string label = "Nhân sự")
        => Select("nhan_su", label, model, field, StaffFields);
    private static SalesFilterSpec Year(string model) => Select("nam", "Năm", model, "year", YearFields);
    private static SalesFilterSpec Month(string model) => Select("thang", "Tháng", model, "month_no", MonthFields);
    private static SalesFilterSpec Platform(string model) => Select("nen_tang", "Nền tảng", model, "r.platform");
    private static SalesFilterSpec Brand(string model) => Select("brand", "Brand", model, "r.brand");

    public static IReadOnlyList<SalesPageSpec> Pages { get; } =
    [
        new(PageKpi, "Quản lý KPI", "fund",
            [Staff(KpiMonthly), Year(KpiMonthly), Month(KpiMonthly)],
            [
                Banner("QUẢN LÝ KPI & HIỆU SUẤT NHÂN SỰ — CN MED", "KPI phân bổ và hiệu suất thực tế của từng nhân sự theo tháng"),
                Label("KPI NHÂN SỰ THEO THÁNG", 0, 4, 24, 2, "#531dab", "h2"),
                Tabs("kpi_tabs", 0, 6, 24, 12, [.. TeamTabs.Select(t => (t.Key, t.Team))]),
                .. TeamTabs.Select(t => Widget($"sal01_tbl_kpi_{t.Key}", 0, 0, 24, 10, "kpi_tabs", t.Key)),
                Label("HIỆU SUẤT NHÂN SỰ", 0, 18, 24, 2, "#531dab", "h2"),
                Tabs("perf_tabs", 0, 20, 24, 12, [.. TeamTabs.Select(t => (t.Key, t.Team))]),
                .. TeamTabs.Select(t => Widget($"sal01_tbl_perf_{t.Key}", 0, 0, 24, 10, "perf_tabs", t.Key)),
            ]),

        new(PageContent, "Quản lý Content_Media", "unordered-list",
            [
                Select("pic", "P.I.C", Content, "r.pic"),
                Select("nguoi_duyet", "Người duyệt", Content, "r.reviewer"),
                Select("nhan_su_media", "Nhân sự Media", Content, "r.media_staff"),
                DateRange("deadline_content", "Deadline content", "r.deadline_content"),
                DateRange("deadline_media", "Deadline media", "r.deadline_media"),
            ],
            [
                Banner("NGHIỆP VỤ CONTENT - MEDIA — CN MED", "Order content, phân công P.I.C / Media và theo dõi deadline"),
                Widget("sal01_tbl_content", 0, 4, 24, 14),
            ]),

        new(PageBookingReport, "Dashboard báo cáo", "pie-chart",
            [
                DateRange("ngay", "Ngày", "r.report_date", "r.week_start", "r.month", "r.stat_date"),
                Year(BkDaily), Month(BkDaily), Staff(BkDaily), Platform(BkDaily), Brand(BkDaily),
            ],
            [
                NavButton("WorkSpace", "appstore", PageBookingWorkspace, 16, 0, 4, 3),
                LinkButton("File Base", "database", FileBaseUrl, 20, 0, 4, 3, "_blank"),
                Label("BÁO CÁO BOOKING", 0, 0, 16, 3, "#d4380d", "h2"),
                Tabs("report_tabs", 0, 3, 24, 12, ("weekly", "Báo cáo Booking Weekly"), ("daily", "Báo cáo Booking Daily"), ("monthly", "Báo cáo Booking Monthly")),
                Widget("sal01_tbl_bk_weekly", 0, 0, 24, 10, "report_tabs", "weekly"),
                Widget("sal01_tbl_bk_daily", 0, 0, 24, 10, "report_tabs", "daily"),
                Widget("sal01_tbl_bk_monthly", 0, 0, 24, 10, "report_tabs", "monthly"),
                Label("HIỆU SUẤT BOOKING", 0, 15, 24, 2, "#d4380d", "h2"),
                Tabs("perf_tabs", 0, 17, 24, 26, ("tong_quan", "Hiệu suất Booking Tổng quan"), ("nhan_su", "Hiệu suất Nhân sự Booking")),
                .. KpiRow(0, 6, "perf_tabs", "tong_quan", "sal01_kpi_bk_contacts", "sal01_kpi_bk_sold", "sal01_kpi_bk_cost", "sal01_kpi_bk_accept_rate"),
                .. KpiRow(3, 8, "perf_tabs", "tong_quan", "sal01_kpi_bk_revenue", "sal01_kpi_bk_return_rate", "sal01_kpi_bk_video_rate"),
                Widget("sal01_combo_bk_revenue_sold", 0, 6, 24, 8, "perf_tabs", "tong_quan"),
                Widget("sal01_area_bk_accept_rate", 0, 14, 12, 8, "perf_tabs", "tong_quan"),
                Widget("sal01_area_bk_return_rate", 12, 14, 12, 8, "perf_tabs", "tong_quan"),
                Widget("sal01_rank_bk_gmv_staff", 0, 0, 8, 8, "perf_tabs", "nhan_su"),
                Widget("sal01_rank_bk_contacts_staff", 8, 0, 8, 8, "perf_tabs", "nhan_su"),
                Widget("sal01_rank_bk_accepted_staff", 16, 0, 8, 8, "perf_tabs", "nhan_su"),
                Widget("sal01_pivot_bk_staff_platform", 0, 8, 24, 7, "perf_tabs", "nhan_su"),
                Widget("sal01_bar_bk_cost_staff_month", 0, 15, 24, 8, "perf_tabs", "nhan_su"),
            ]),

        new(PageBookingWorkspace, "Workspace Booking", "block",
            [],
            [
                Banner("WORKSPACE BOOKING — CN MED", "Kịch bản, cấu hình rank và mục lục tài liệu của nhóm Booking"),
                Tabs("ws_tabs", 0, 4, 18, 13, ("kich_ban", "Kịch bản Booking"), ("rank_aff", "Cấu hình rank Affiliate"), ("rank_ns", "Cấu hình rank nhân sự Booking"), ("workspace", "Workspace")),
                Widget("sal01_tbl_scripts", 0, 0, 24, 11, "ws_tabs", "kich_ban"),
                Widget("sal01_tbl_rank_affiliate", 0, 0, 24, 11, "ws_tabs", "rank_aff"),
                Widget("sal01_tbl_rank_staff", 0, 0, 24, 11, "ws_tabs", "rank_ns"),
                Widget("sal01_tbl_workspace", 0, 0, 24, 11, "ws_tabs", "workspace"),
                Label("Click here to navigate", 18, 4, 6, 1, "#8c8c8c", "body"),
                NavButton("Báo cáo", "bar-chart", PageBookingReport, 18, 5, 6, 3),
                NavButton("Booking", "team", PageBookingProcess, 18, 8, 6, 3),
                NavButton("Nhân sự booking", "fund", PageBookingKpi, 18, 11, 6, 3),
            ]),

        new(PageBookingProcess, "Quy trình booking", "partition",
            [
                Staff(Collab), Platform(Resources), Brand(Collab), Month(TargetBooking),
                DateRange("ngay", "Ngày", "r.contact_date", "r.month", "r.post_time", "r.week_start", "r.record_date"),
            ],
            [
                Banner("QUY TRÌNH BOOKING — CN MED", "Mục tiêu, tài nguyên KOC, tiến độ hợp tác, rank và plan booking"),
                Tabs("proc_tabs", 0, 4, 24, 22,
                    ("muc_tieu", "Mục tiêu Booking"), ("tai_nguyen", "Tài nguyên"), ("tien_do", "Tiến độ Booking"), ("kpi", "KPI nhân sự"),
                    ("rank_koc", "Rank KOC/KOL"), ("plan", "Plan Booking"), ("air_video", "Tiến độ air video"), ("rank_ns", "Rank nhân sự Booking")),
                Widget("sal01_tbl_target_booking", 0, 0, 24, 12, "proc_tabs", "muc_tieu"),
                Widget("sal01_tbl_resources", 0, 0, 24, 12, "proc_tabs", "tai_nguyen"),
                Widget("sal01_tbl_collab", 0, 0, 24, 12, "proc_tabs", "tien_do"),
                Widget("sal01_tbl_kpi_booking", 0, 0, 24, 12, "proc_tabs", "kpi"),
                Widget("sal01_tbl_rank_history", 0, 0, 24, 10, "proc_tabs", "rank_koc"),
                Label("Cấu hình rank Affiliate", 0, 10, 24, 2, "#d4380d", "h3", "proc_tabs", "rank_koc"),
                Widget("sal01_tbl_rank_affiliate", 0, 12, 24, 8, "proc_tabs", "rank_koc"),
                Widget("sal01_tbl_plan_booking", 0, 0, 24, 12, "proc_tabs", "plan"),
                Widget("sal01_tbl_air_videos", 0, 0, 24, 12, "proc_tabs", "air_video"),
                Widget("sal01_tbl_perf_booking_week", 0, 0, 24, 12, "proc_tabs", "rank_ns"),
            ]),

        new(PageRankKoc, "Rank KOC", "trophy",
            [
                Select("thang_rank", "Tháng", RankHistory, "r.month_text"),
                Select("tuan_rank", "Tuần", RankHistory, "r.week_text"),
                Select("rank", "Rank", RankHistory, "r.rank"),
            ],
            [
                Label("RANK KOC/KOL THEO THÁNG > TUẦN", 0, 0, 24, 2, "#d4380d", "h2"),
                Widget("sal01_tbl_rank_history", 0, 2, 24, 16),
            ]),

        new(PageBookingKpi, "KPI & hiệu suất nhân sự Booking", "border",
            [Staff(KpiBooking), Month(KpiBooking)],
            [
                Tabs("bk_kpi_tabs", 0, 0, 24, 14, ("kpi", "KPI Nhân sự"), ("tuan", "Hiệu suất nhân sự booking Tuần"), ("thang", "Hiệu suất nhân sự booking Tháng")),
                Widget("sal01_tbl_kpi_booking", 0, 0, 24, 12, "bk_kpi_tabs", "kpi"),
                Widget("sal01_tbl_perf_booking_week", 0, 0, 24, 12, "bk_kpi_tabs", "tuan"),
                Widget("sal01_tbl_perf_booking_month", 0, 0, 24, 12, "bk_kpi_tabs", "thang"),
            ]),

        new(PageCustomerAnalysis, "Phân tích khách hàng", "pie-chart",
            [
                Select("khu_vuc", "Khu vực", Customers, "r.region"),
                Select("nganh_nghe", "Ngành nghề", Customers, "r.industry"),
                Staff(Customers, "r.owner", "Nhân sự phụ trách"),
            ],
            [
                .. KpiRow(0, 6, null, null, "sal01_kpi_customers_total", "sal01_kpi_customers_active", "sal01_kpi_customers_focus", "sal01_kpi_customers_closed"),
                Widget("sal01_pie_customers_region", 0, 3, 12, 8),
                Widget("sal01_pie_customers_status", 12, 3, 12, 8),
                Widget("sal01_pie_customers_industry", 0, 11, 12, 8),
                Widget("sal01_pie_customers_size", 12, 11, 12, 8),
                Widget("sal01_bar_customers_profit", 0, 19, 24, 8),
            ]),

        new(PageTargets, "Quản lý mục tiêu kinh doanh", "check-square",
            [Year(SalesStaff)],
            [
                Tabs("target_tabs", 0, 0, 24, 12, ("nhan_vien", "Quản lý nhân viên bán hàng"), ("muc_tieu", "Quản lý mục tiêu bán hàng")),
                Widget("sal01_tbl_sales_staff", 0, 0, 24, 10, "target_tabs", "nhan_vien"),
                Widget("sal01_tbl_sales_targets", 0, 0, 24, 10, "target_tabs", "muc_tieu"),
            ]),

        new(PageProducts, "Quản lý sản phẩm", "appstore",
            [
                Select("trang_thai", "Trạng thái", ProductsModel, "r.status"),
                NumberRange("gia_ban", "Giá bán", "r.price"),
                Search("ten", "Tên sản phẩm", "r.title"),
                DateRange("ngay_tao", "Ngày tạo", "r.create_time"),
            ],
            [
                Label("DANH SÁCH SẢN PHẨM", 0, 0, 18, 2, "#d4380d", "h2"),
                NavButton("Phân tích sản phẩm", "fund", PageProductInfo, 18, 0, 6),
                Widget("sal01_tbl_products", 0, 2, 24, 14),
            ]),

        new(PageCustomers, "Quản lý khách hàng", "contacts",
            [Select("khu_vuc", "Khu vực", Customers, "r.region"), Staff(Customers, "r.owner", "Nhân sự phụ trách")],
            [
                Tabs("customer_tabs", 0, 0, 24, 14, ("thong_tin", "Thông tin khách hàng"), ("tiem_nang", "Khách hàng tiềm năng"), ("cham_soc", "Chăm sóc khách hàng")),
                Widget("sal01_tbl_customers", 0, 0, 24, 12, "customer_tabs", "thong_tin"),
                Widget("sal01_tbl_leads", 0, 0, 24, 12, "customer_tabs", "tiem_nang"),
                Widget("sal01_tbl_customer_care", 0, 0, 24, 12, "customer_tabs", "cham_soc"),
            ]),

        new(PageOrders, "Quản lý đơn đặt hàng", "aim",
            [
                DateRange("ngay", "Ngày đặt hàng", "r.create_time"),
                Select("trang_thai", "Trạng thái", OrdersModel, "r.status"),
                Select("thanh_toan", "Phương thức thanh toán", OrdersModel, "r.payment_method"),
            ],
            [
                Label("CHI TIẾT ĐƠN HÀNG", 0, 0, 24, 2, "#d4380d", "h2"),
                Widget("sal01_tbl_orders", 0, 2, 24, 14),
            ]),

        new(PageRoutes, "Theo dõi đi tuyến", "environment",
            [
                Staff(Routes, "r.staff", "Nhân viên"),
                Select("khu_vuc", "Khu vực", Routes, "r.region"),
                DateRange("ngay", "Ngày đi tuyến", "r.route_date"),
            ],
            [
                Section("bo_cuc", "Bố cục", 0, 0, 24, 10),
                Widget("sal01_kpi_routes_trips", 0, 0, 6, 4, "bo_cuc"),
                Widget("sal01_gauge_routes_success", 0, 4, 6, 5, "bo_cuc"),
                Widget("sal01_bar_routes_staff", 6, 0, 9, 9, "bo_cuc"),
                Widget("sal01_bar_routes_month", 15, 0, 9, 9, "bo_cuc"),
                Section("bo_cuc_1", "Bố cục 1", 0, 10, 24, 12),
                Label("KẾ HOẠCH ĐI TUYẾN", 0, 0, 24, 2, "#fa8c16", parent: "bo_cuc_1"),
                Widget("sal01_tbl_routes_plan", 0, 2, 24, 9, "bo_cuc_1"),
                Section("bo_cuc_2", "Bố cục 2", 0, 22, 24, 12),
                Label("NHẬT KÍ ĐI TUYẾN", 0, 0, 24, 2, "#fa8c16", parent: "bo_cuc_2"),
                Widget("sal01_tbl_routes_log", 0, 2, 24, 9, "bo_cuc_2"),
            ]),

        new(PageProductInfo, "4.1. Thông tin sản phẩm", "file-text",
            [Select("nhom", "Nhóm sản phẩm", ProductInfo, "r.group"), Select("san_pham", "Sản phẩm", ProductInfo, "r.product")],
            [
                Label("4.1. THÔNG TIN SẢN PHẨM", 0, 0, 24, 2, "#d4380d", "h2"),
                Element("rich_text", new
                {
                    html = "<p>Thông tin sản phẩm, quy cách, giá niêm yết và mô tả do AI của Lark sinh (thành phần, công dụng, cách dùng, đối tượng).</p>",
                }, 0, 2, 24, 2),
                Widget("sal01_tbl_product_info", 0, 4, 24, 12),
            ]),

        new(PageLiveDashboard, "Dashboard Livestream", "pie-chart",
            [
                DateRange("ngay", "Ngày live", "r.start_time", "r.live_date", "r.report_date"),
                Year(LiveDaily), Month(LiveDaily),
                Staff(LiveDaily, "r.host", "Host"), Platform(LiveDaily), Brand(LiveDaily),
            ],
            [
                Label("REPORT LIVE", 0, 0, 16, 3, "#d4380d", "h2"),
                NavButton("WorkSpace", "appstore", PageLiveWorkspace, 16, 0, 4, 3),
                LinkButton("File Base", "database", FileBaseUrl, 20, 0, 4, 3, "_blank"),
                Section("bo_cuc", "Bố cục", 0, 3, 24, 46),
                Widget("sal01_kpi_live_gmv", 0, 0, 6, 4, "bo_cuc"),
                Widget("sal01_line_live_gmv_daily", 6, 0, 18, 7, "bo_cuc"),
                Widget("sal01_kpi_live_gmv_24h", 0, 7, 6, 4, "bo_cuc"),
                Widget("sal01_line_live_gmv_month", 6, 7, 18, 7, "bo_cuc"),
                Widget("sal01_kpi_live_orders", 0, 14, 6, 4, "bo_cuc"),
                Widget("sal01_line_live_orders_daily", 6, 14, 18, 7, "bo_cuc"),
                Widget("sal01_kpi_live_items", 0, 21, 6, 4, "bo_cuc"),
                Widget("sal01_line_live_orders_month", 6, 21, 18, 7, "bo_cuc"),
                .. KpiRow(28, 6, "bo_cuc", null, "sal01_kpi_live_order_rate", "sal01_kpi_live_aov", "sal01_kpi_live_cost", "sal01_kpi_live_room_rate"),
                Widget("sal01_pie_live_shift", 0, 31, 12, 7, "bo_cuc"),
                Widget("sal01_pie_live_rating", 12, 31, 12, 7, "bo_cuc"),
                Widget("sal01_rank_live_hours", 0, 38, 8, 8, "bo_cuc"),
                Widget("sal01_rank_live_order_rate", 8, 38, 8, 8, "bo_cuc"),
                Widget("sal01_rank_live_revenue", 16, 38, 8, 8, "bo_cuc"),
                Section("bo_cuc_2", "Bố cục 2", 0, 49, 24, 19),
                .. KpiRow(0, 6, "bo_cuc_2", null, "sal01_kpi_live_revenue_all", "sal01_kpi_live_cost_per_order", "sal01_kpi_live_ads_cost", "sal01_kpi_live_ac"),
                Widget("sal01_bar_live_platform_cost_revenue", 0, 3, 12, 8, "bo_cuc_2"),
                Widget("sal01_bar_live_platform_sku", 12, 3, 12, 8, "bo_cuc_2"),
                Widget("sal01_area_live_revenue_cost", 0, 11, 12, 8, "bo_cuc_2"),
                Widget("sal01_area_live_orders", 12, 11, 12, 8, "bo_cuc_2"),
            ]),

        new(PageLiveWorkspace, "Workspace livestream", "video-camera",
            [
                Staff(Hosts, "r.host", "Host"), Platform(LiveSchedule), Brand(LiveSchedule), Month(LivePlan),
                DateRange("ngay", "Ngày", "r.live_date", "r.use_date", "r.start_time", "r.report_date", "r.week_start", "r.month", "r.apply_date"),
            ],
            [
                Banner("WORKSPACE LIVESTREAM — CN MED", "Host, kế hoạch, lịch live, banner, báo cáo kết quả và set deal"),
                Tabs("live_tabs", 0, 4, 24, 34,
                    ("host", "Danh sách Host"), ("ke_hoach", "Kế hoạch livestream"), ("lich", "Lịch livestream hàng tháng (Host đăng ký)"),
                    ("banner", "Lịch sử dụng banner"), ("bao_cao", "Báo cáo kết quả livestream"), ("set_deal", "Set deal")),
                Widget("sal01_tbl_hosts", 0, 0, 24, 10, "live_tabs", "host"),
                Widget("sal01_tbl_live_plan", 0, 0, 24, 10, "live_tabs", "ke_hoach"),
                Widget("sal01_tbl_kpi_live", 0, 10, 24, 10, "live_tabs", "ke_hoach"),
                Widget("sal01_tbl_live_schedule", 0, 0, 24, 12, "live_tabs", "lich"),
                Widget("sal01_tbl_banners", 0, 0, 24, 10, "live_tabs", "banner"),
                Widget("sal01_tbl_live_sessions", 0, 0, 24, 8, "live_tabs", "bao_cao"),
                Widget("sal01_tbl_live_ads", 0, 8, 24, 8, "live_tabs", "bao_cao"),
                Widget("sal01_tbl_live_weekly", 0, 16, 24, 8, "live_tabs", "bao_cao"),
                Widget("sal01_tbl_live_monthly", 0, 24, 24, 8, "live_tabs", "bao_cao"),
                Widget("sal01_tbl_set_deal", 0, 0, 24, 10, "live_tabs", "set_deal"),
            ]),
    ];

    public static IReadOnlyList<SalesMenuSpec> Menu { get; } =
    [
        SalesMenuSpec.Item("Quản lý KPI", "fund", PageKpi),
        SalesMenuSpec.Item("Quản lý Content_Media", "unordered-list", PageContent),
        SalesMenuSpec.Group("Quản lý booking", "folder",
            SalesMenuSpec.Item("Dashboard báo cáo", "pie-chart", PageBookingReport),
            SalesMenuSpec.Item("Workspace Booking", "block", PageBookingWorkspace),
            SalesMenuSpec.Item("Quy trình booking", "partition", PageBookingProcess),
            SalesMenuSpec.Item("Rank KOC", "trophy", PageRankKoc),
            SalesMenuSpec.Item("KPI & hiệu suất nhân sự Booking", "border", PageBookingKpi)),
        SalesMenuSpec.Group("Quản lý khách hàng B2B", "folder",
            SalesMenuSpec.Group("Báo cáo vận hành", "folder",
                SalesMenuSpec.Item("Phân tích khách hàng", "pie-chart", PageCustomerAnalysis)),
            SalesMenuSpec.Item("Quản lý mục tiêu kinh doanh", "check-square", PageTargets),
            SalesMenuSpec.Item("Quản lý sản phẩm", "appstore", PageProducts),
            SalesMenuSpec.Item("Quản lý khách hàng", "contacts", PageCustomers),
            SalesMenuSpec.Item("Quản lý đơn đặt hàng", "aim", PageOrders),
            SalesMenuSpec.Item("Theo dõi đi tuyến", "environment", PageRoutes)),
        SalesMenuSpec.Group("4. Thông tin sản phẩm", "folder",
            SalesMenuSpec.Item("4.1. Thông tin sản phẩm", "file-text", PageProductInfo)),
        SalesMenuSpec.Group("Quản lý livestream", "folder",
            SalesMenuSpec.Item("Dashboard Livestream", "pie-chart", PageLiveDashboard),
            SalesMenuSpec.Item("Workspace livestream", "video-camera", PageLiveWorkspace)),
    ];
}
