using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using AppCore.Domain.Enums;
using System.Collections.Generic;
using static AppCore.Application.Features.DashboardStudio.Sales.SalesSpecBuilders;

namespace AppCore.Application.Features.DashboardStudio.Sales;

public static class WarehouseAppCatalog
{
    public static AppCatalog Definition => new("KHO-01", "kho", "kho-01", "KHO-01_Quản lý kho_CN MED", "database",
        "Tồn kho, cảnh báo sắp hết hàng và nhật ký nhập – xuất kho", DepartmentEnum.WAREHOUSE.ToString(), 20,
        Datasets, Models, Widgets, Pages, Menu);

    private const string Stock = "kho01_stock";
    private const string Moves = "kho01_moves";
    private const string PageOverview = "kho01-tong-quan-kho";
    private const string PageMoves = "kho01-nhap-xuat-kho";
    private const string Number = "number:0";
    private const string MoneyFmt = "money:VND:compact";

    private static readonly IReadOnlyList<SalesDatasetSpec> Datasets =
    [
        new("stock", null, "tblKhoTonKho01", "1. Tồn kho",
        [
            Text("sku", Lark("SKU"), "SKU"),
            Option("product", Lark("Sản phẩm"), "Sản phẩm"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("warehouse", Lark("Kho"), "Kho"),
            Int("on_hand", Lark("Tồn thực tế"), "Tồn thực tế"),
            Int("reserved", Lark("Đang giữ cho đơn"), "Đang giữ cho đơn"),
            Int("available", Lark("Có thể bán"), "Có thể bán"),
            Int("min_stock", Lark("Tồn tối thiểu"), "Tồn tối thiểu"),
            Money("unit_cost", Lark("Giá vốn"), "Giá vốn"),
            Money("value", Lark("Giá trị tồn"), "Giá trị tồn"),
            Date("expiry", Lark("Hạn sử dụng gần nhất"), "Hạn sử dụng gần nhất"),
            Option("status", Lark("Tình trạng"), "Tình trạng"),
        ]),
        new("moves", null, "tblKhoNhapXuat01", "2. Nhập xuất kho",
        [
            Text("code", Lark("Mã phiếu"), "Mã phiếu"),
            Date("move_date", Lark("Ngày"), "Ngày"),
            Option("kind", Lark("Loại phiếu"), "Loại phiếu"),
            Text("sku", Lark("SKU"), "SKU"),
            Option("product", Lark("Sản phẩm"), "Sản phẩm"),
            Option("brand", Lark("Brand"), "Brand"),
            Option("warehouse", Lark("Kho"), "Kho"),
            Int("quantity", Lark("Số lượng"), "Số lượng"),
            Money("value", Lark("Giá trị"), "Giá trị"),
            Person("staff", Lark("Người thực hiện"), "Người thực hiện"),
            Text("note", Lark("Ghi chú"), "Ghi chú"),
        ]),
    ];

    private static readonly IReadOnlyList<SalesModelSpec> Models =
    [
        new(Stock, "KHO-01 · Tồn kho", "Tồn kho hiện tại theo sản phẩm và kho", [new SalesSourceRef("r", "stock")], [], [],
        [
            Dim("r.sku"), Dim("r.product"), Dim("r.brand"), Dim("r.warehouse"), Dim("r.status"), Attr("r.expiry"),
            Sum("r.on_hand"), Sum("r.reserved"), Sum("r.available"), Sum("r.min_stock"), Avg("r.unit_cost"), Sum("r.value"),
        ]),
        new(Moves, "KHO-01 · Nhập xuất kho", "Nhật ký phiếu nhập, xuất, hoàn", [new SalesSourceRef("r", "moves")], [],
        [
            Calc("qty_in", "IF(r.kind = 'Nhập kho', r.quantity, 0)", DataTypes.Integer),
            Calc("qty_out", "IF(r.kind = 'Xuất kho', r.quantity, 0)", DataTypes.Integer),
            Calc("qty_return", "IF(r.kind = 'Hàng hoàn', r.quantity, 0)", DataTypes.Integer),
        ],
        [
            Time("r.move_date"), Id("r.code"), Dim("r.kind"), Dim("r.sku"), Dim("r.product"), Dim("r.brand"),
            Dim("r.warehouse"), Dim("r.staff"), Attr("r.note"), Sum("r.quantity"), Sum("r.value"),
            Sum("qty_in", "Nhập"), Sum("qty_out", "Xuất"), Sum("qty_return", "Hoàn"),
        ]),
    ];

    private static SalesWidgetSpec Kpi(string code, string title, string model, QuerySpec query, string format = Number)
        => new(code, title, WidgetTypes.Kpi, model, query, new { title, numberFormat = format });

    private static readonly IReadOnlyList<SalesWidgetSpec> Widgets =
    [
        Kpi("kho01_kpi_on_hand", "Tổng tồn thực tế", Stock, KpiQuery(M("r.on_hand"))),
        Kpi("kho01_kpi_available", "Có thể bán", Stock, KpiQuery(M("r.available"))),
        Kpi("kho01_kpi_value", "Giá trị tồn kho", Stock, KpiQuery(M("r.value")), MoneyFmt),
        Kpi("kho01_kpi_low", "Dòng hàng sắp hết", Stock, KpiQuery(M("r.sku", "count", "low"), null, null, Eq("r.status", "Sắp hết"))),
        new("kho01_bar_product", "Tồn kho theo sản phẩm", WidgetTypes.Bar, Stock,
            Agg([D("r.product")], [M("r.available"), M("r.min_stock")], [Desc("r.available")], limit: 12),
            new { title = "Tồn kho theo sản phẩm (so với tồn tối thiểu)", legend = "bottom", horizontal = true, numberFormat = Number }),
        new("kho01_pie_warehouse", "Giá trị tồn theo kho", WidgetTypes.Pie, Stock,
            Agg([D("r.warehouse")], [M("r.value")], [Desc("r.value")]),
            new { title = "Giá trị tồn theo kho", legend = "bottom", donut = false, numberFormat = MoneyFmt, showPercent = true }),
        new("kho01_tbl_stock", "Chi tiết tồn kho", WidgetTypes.Table, Stock, Rows(
            ["r.sku", "r.product", "r.brand", "r.warehouse", "r.on_hand", "r.reserved", "r.available", "r.min_stock", "r.value", "r.expiry", "r.status"],
            Asc("r.available")), new { title = "Chi tiết tồn kho" }),
        Kpi("kho01_kpi_in", "Số lượng nhập", Moves, KpiQuery(M("qty_in"), compareOn: "r.move_date")),
        Kpi("kho01_kpi_out", "Số lượng xuất", Moves, KpiQuery(M("qty_out"), compareOn: "r.move_date")),
        Kpi("kho01_kpi_return", "Số lượng hoàn", Moves, KpiQuery(M("qty_return"), compareOn: "r.move_date")),
        new("kho01_bar_moves", "Nhập – xuất – hoàn theo tuần", WidgetTypes.Bar, Moves,
            Agg([D("r.move_date", "week")], [M("qty_in"), M("qty_out"), M("qty_return")], [Asc("r.move_date")]),
            new { title = "Nhập – xuất – hoàn theo tuần", legend = "bottom", numberFormat = Number }),
        new("kho01_tbl_moves", "Nhật ký nhập xuất kho", WidgetTypes.Table, Moves, Rows(
            ["r.move_date", "r.code", "r.kind", "r.sku", "r.product", "r.warehouse", "r.quantity", "r.value", "r.staff", "r.note"],
            Desc("r.move_date")), new { title = "Nhật ký nhập xuất kho" }),
    ];

    private static readonly IReadOnlyList<SalesPageSpec> Pages =
    [
        new(PageOverview, "Tổng quan tồn kho", "database",
            [Select("kho", "Kho", Stock, "r.warehouse"), Select("brand", "Brand", Stock, "r.brand"), Select("tinh_trang", "Tình trạng", Stock, "r.status")],
            [
                Banner("TỔNG QUAN TỒN KHO", "Tồn thực tế, hàng có thể bán và cảnh báo sắp hết"),
                Widget("kho01_kpi_on_hand", 0, 4, 6, 4), Widget("kho01_kpi_available", 6, 4, 6, 4),
                Widget("kho01_kpi_value", 12, 4, 6, 4), Widget("kho01_kpi_low", 18, 4, 6, 4),
                Widget("kho01_bar_product", 0, 8, 15, 10), Widget("kho01_pie_warehouse", 15, 8, 9, 10),
                Widget("kho01_tbl_stock", 0, 18, 24, 12),
            ]),
        new(PageMoves, "Nhập – xuất kho", "swap",
            [DateRange("ngay", "Ngày", "r.move_date"), Select("kho", "Kho", Moves, "r.warehouse"), Select("loai", "Loại phiếu", Moves, "r.kind")],
            [
                Banner("NHẬP – XUẤT KHO", "Biến động hàng hoá theo thời gian"),
                Widget("kho01_kpi_in", 0, 4, 8, 4), Widget("kho01_kpi_out", 8, 4, 8, 4), Widget("kho01_kpi_return", 16, 4, 8, 4),
                Widget("kho01_bar_moves", 0, 8, 24, 10),
                Widget("kho01_tbl_moves", 0, 18, 24, 12),
            ]),
    ];

    private static readonly IReadOnlyList<SalesMenuSpec> Menu =
    [
        SalesMenuSpec.Item("Tổng quan tồn kho", "database", PageOverview),
        SalesMenuSpec.Item("Nhập – xuất kho", "swap", PageMoves),
    ];
}
