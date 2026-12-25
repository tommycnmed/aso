using AppCore.Domain.Constants;
using System.Collections.Generic;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record SystemMetricDefinition(string Code, string Label, string Expression, string? Format = null);

public sealed record SystemModelDefinition(
    string Code,
    string Name,
    string Description,
    DataModelDefinition Definition,
    IReadOnlyList<SystemMetricDefinition> Metrics);

public static class SystemModelCatalog
{
    public const string ProductsCode = "sys_products";
    public const string CampaignsCode = "sys_campaigns";
    public const string CreatorsCode = "sys_creators";
    public const string MetricSnapshotsCode = "sys_metric_snapshots";

    private static ModelTableColumn Col(string key, string? semanticTag = null)
        => new() { Key = key, SemanticTag = semanticTag };

    private static readonly SystemModelDefinition Products = new(
        ProductsCode,
        "Sản phẩm (hệ thống)",
        "Bảng products của tenant — chỉ đọc, cấp sẵn cho widget.",
        new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "p",
                    Kind = ModelSourceKinds.Table,
                    Table = SystemTableCatalog.Products,
                    Columns =
                    [
                        Col("id"), Col("sku"), Col("name"), Col("category", "category"), Col("gmv"),
                        Col("revenue"), Col("orders"), Col("conversion_rate"), Col("profit"),
                        Col("trend_pct"), Col("sub_tenant_id"),
                    ],
                },
            ],
            Output =
            [
                new() { Key = "p.id", Role = FieldRoles.Id, Label = "Mã sản phẩm" },
                new() { Key = "p.sku", Role = FieldRoles.Attribute, Label = "SKU" },
                new() { Key = "p.name", Role = FieldRoles.Dimension, Label = "Sản phẩm" },
                new() { Key = "p.category", Role = FieldRoles.Dimension, Label = "Ngành hàng", SemanticTag = "category" },
                new() { Key = "p.gmv", Role = FieldRoles.Measure, Label = "GMV", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "p.revenue", Role = FieldRoles.Measure, Label = "Doanh thu", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "p.orders", Role = FieldRoles.Measure, Label = "Đơn hàng", DefaultAgg = Aggregations.Sum, Format = "number:0" },
                new() { Key = "p.conversion_rate", Role = FieldRoles.Attribute, Label = "Tỷ lệ chuyển đổi", Format = "percent:1" },
                new() { Key = "p.profit", Role = FieldRoles.Measure, Label = "Lợi nhuận", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "p.trend_pct", Role = FieldRoles.Attribute, Label = "Xu hướng", Format = "number:1" },
            ],
            RowSecurity = new() { SubTenantField = "p.sub_tenant_id" },
        },
        []);

    private static readonly SystemModelDefinition Campaigns = new(
        CampaignsCode,
        "Chiến dịch (hệ thống)",
        "Bảng campaigns của tenant — chỉ đọc, cấp sẵn cho widget.",
        new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "c",
                    Kind = ModelSourceKinds.Table,
                    Table = SystemTableCatalog.Campaigns,
                    Columns =
                    [
                        Col("id"), Col("name"), Col("status", "status"), Col("budget"), Col("cost"),
                        Col("gmv"), Col("roas"), Col("roi"), Col("profit"), Col("sub_tenant_id"),
                    ],
                },
            ],
            Output =
            [
                new() { Key = "c.id", Role = FieldRoles.Id, Label = "Mã chiến dịch" },
                new() { Key = "c.name", Role = FieldRoles.Dimension, Label = "Chiến dịch" },
                new() { Key = "c.status", Role = FieldRoles.Dimension, Label = "Trạng thái", SemanticTag = "status" },
                new() { Key = "c.budget", Role = FieldRoles.Measure, Label = "Ngân sách", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "c.cost", Role = FieldRoles.Measure, Label = "Chi phí", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "c.gmv", Role = FieldRoles.Measure, Label = "GMV", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "c.roas", Role = FieldRoles.Attribute, Label = "ROAS", Format = "number:2" },
                new() { Key = "c.roi", Role = FieldRoles.Attribute, Label = "ROI", Format = "number:2" },
                new() { Key = "c.profit", Role = FieldRoles.Measure, Label = "Lợi nhuận", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
            ],
            RowSecurity = new() { SubTenantField = "c.sub_tenant_id" },
        },
        []);

    private static readonly SystemModelDefinition Creators = new(
        CreatorsCode,
        "Creator / KOC (hệ thống)",
        "Bảng creators của tenant — chỉ đọc, cấp sẵn cho widget.",
        new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "cr",
                    Kind = ModelSourceKinds.Table,
                    Table = SystemTableCatalog.Creators,
                    Columns =
                    [
                        Col("id"), Col("handle"), Col("name"), Col("group_name", "creator_group"),
                        Col("status", "status"), Col("gmv"), Col("orders"), Col("conversion_rate"),
                        Col("commission"), Col("net_profit"), Col("sub_tenant_id"),
                    ],
                },
            ],
            Output =
            [
                new() { Key = "cr.id", Role = FieldRoles.Id, Label = "Mã creator" },
                new() { Key = "cr.handle", Role = FieldRoles.Attribute, Label = "Tài khoản" },
                new() { Key = "cr.name", Role = FieldRoles.Dimension, Label = "Creator" },
                new() { Key = "cr.group_name", Role = FieldRoles.Dimension, Label = "Nhóm" },
                new() { Key = "cr.status", Role = FieldRoles.Dimension, Label = "Trạng thái", SemanticTag = "status" },
                new() { Key = "cr.gmv", Role = FieldRoles.Measure, Label = "GMV", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "cr.orders", Role = FieldRoles.Measure, Label = "Đơn hàng", DefaultAgg = Aggregations.Sum, Format = "number:0" },
                new() { Key = "cr.conversion_rate", Role = FieldRoles.Attribute, Label = "Tỷ lệ chuyển đổi", Format = "percent:1" },
                new() { Key = "cr.commission", Role = FieldRoles.Measure, Label = "Hoa hồng", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "cr.net_profit", Role = FieldRoles.Measure, Label = "Lợi nhuận ròng", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
            ],
            RowSecurity = new() { SubTenantField = "cr.sub_tenant_id" },
        },
        []);

    private static readonly SystemModelDefinition MetricSnapshots = new(
        MetricSnapshotsCode,
        "Chỉ số theo ngày (hệ thống)",
        "Bảng dashboard_metric_snapshots nối sub_tenants — nguồn KPI và biểu đồ thời gian.",
        new DataModelDefinition
        {
            Sources =
            [
                new()
                {
                    Alias = "m",
                    Kind = ModelSourceKinds.Table,
                    Table = SystemTableCatalog.MetricSnapshots,
                    Columns =
                    [
                        Col("id"), Col("sub_tenant_id"), Col("period_type"), Col("period_start"),
                        Col("period_end"), Col("revenue"), Col("profit"), Col("gmv"), Col("ad_cost"),
                        Col("orders"),
                    ],
                },
                new()
                {
                    Alias = "st",
                    Kind = ModelSourceKinds.Table,
                    Table = SystemTableCatalog.SubTenants,
                    Columns = [Col("id"), Col("name", "sub_tenant")],
                },
            ],
            Joins =
            [
                new() { Type = "left", Alias = "st", On = [["m.sub_tenant_id", "st.id"]] },
            ],
            Output =
            [
                new() { Key = "m.id", Role = FieldRoles.Id, Label = "Mã bản ghi" },
                new() { Key = "m.period_start", Role = FieldRoles.Time, Label = "Ngày" },
                new() { Key = "m.period_type", Role = FieldRoles.Dimension, Label = "Kỳ" },
                new() { Key = "m.revenue", Role = FieldRoles.Measure, Label = "Doanh thu", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "m.profit", Role = FieldRoles.Measure, Label = "Lợi nhuận", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "m.gmv", Role = FieldRoles.Measure, Label = "GMV", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "m.ad_cost", Role = FieldRoles.Measure, Label = "Chi phí quảng cáo", DefaultAgg = Aggregations.Sum, Format = "money:VND" },
                new() { Key = "m.orders", Role = FieldRoles.Measure, Label = "Đơn hàng", DefaultAgg = Aggregations.Sum, Format = "number:0" },
                new() { Key = "st.name", Role = FieldRoles.Dimension, Label = "Công ty con", SemanticTag = "sub_tenant" },
                new() { Key = "m.sub_tenant_id", Role = FieldRoles.Attribute, Label = "Mã công ty con" },
            ],
            RowSecurity = new() { SubTenantField = "m.sub_tenant_id" },
        },
        [
            new("revenue", "Doanh thu", "SUM(m.revenue)", "money:VND:compact"),
            new("profit", "Lợi nhuận", "SUM(m.profit)", "money:VND:compact"),
            new("gmv", "GMV", "SUM(m.gmv)", "money:VND:compact"),
            new("orders", "Đơn hàng", "SUM(m.orders)", "number:0"),
            new("roas", "ROAS", "RATIO(SUM(m.gmv), SUM(m.ad_cost))", "number:2"),
            new("aov", "Giá trị đơn TB", "RATIO(SUM(m.revenue), SUM(m.orders))", "money:VND"),
        ]);

    public static IReadOnlyList<SystemModelDefinition> All { get; } = [Products, Campaigns, Creators, MetricSnapshots];
}
