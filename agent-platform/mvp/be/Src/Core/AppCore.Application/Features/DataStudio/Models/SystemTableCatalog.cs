using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record SystemTableColumn(string Name, string DataType, string Label, string? DisplayType = null);

public sealed record SystemTable(string Name, string Label, IReadOnlyList<SystemTableColumn> Columns)
{
    public SystemTableColumn? Find(string? column)
        => column is null ? null : Columns.FirstOrDefault(c => string.Equals(c.Name, column, StringComparison.Ordinal));
}

public static class SystemTableCatalog
{
    public const string Products = "products";
    public const string Campaigns = "campaigns";
    public const string Creators = "creators";
    public const string MetricSnapshots = "dashboard_metric_snapshots";
    public const string SubTenants = "sub_tenants";

    private static readonly string[] Tables = [Products, Campaigns, Creators, MetricSnapshots, SubTenants];

    public static readonly IReadOnlyDictionary<string, SystemTable> All = new Dictionary<string, SystemTable>(StringComparer.Ordinal)
    {
        [Products] = new(Products, "Sản phẩm", [
            new("id", DataTypes.Text, "Mã sản phẩm"),
            new("sub_tenant_id", DataTypes.Text, "Công ty con"),
            new("sku", DataTypes.Text, "SKU"),
            new("name", DataTypes.Text, "Sản phẩm"),
            new("category", DataTypes.Text, "Ngành hàng"),
            new("gmv", DataTypes.Money, "GMV"),
            new("revenue", DataTypes.Money, "Doanh thu"),
            new("orders", DataTypes.Integer, "Đơn hàng"),
            new("conversion_rate", DataTypes.Percent, "Tỷ lệ chuyển đổi"),
            new("profit", DataTypes.Money, "Lợi nhuận"),
            new("trend_pct", DataTypes.Percent, "Xu hướng"),
            new("created", DataTypes.DateTime, "Ngày tạo"),
        ]),
        [Campaigns] = new(Campaigns, "Chiến dịch", [
            new("id", DataTypes.Text, "Mã chiến dịch"),
            new("sub_tenant_id", DataTypes.Text, "Công ty con"),
            new("name", DataTypes.Text, "Chiến dịch"),
            new("budget", DataTypes.Money, "Ngân sách"),
            new("cost", DataTypes.Money, "Chi phí"),
            new("gmv", DataTypes.Money, "GMV"),
            new("roas", DataTypes.Decimal, "ROAS"),
            new("roi", DataTypes.Decimal, "ROI"),
            new("profit", DataTypes.Money, "Lợi nhuận"),
            new("status", DataTypes.Enum, "Trạng thái"),
            new("created", DataTypes.DateTime, "Ngày tạo"),
        ]),
        [Creators] = new(Creators, "Creator / KOC", [
            new("id", DataTypes.Text, "Mã creator"),
            new("sub_tenant_id", DataTypes.Text, "Công ty con"),
            new("handle", DataTypes.Text, "Tài khoản"),
            new("name", DataTypes.Text, "Creator"),
            new("group_name", DataTypes.Text, "Nhóm"),
            new("status", DataTypes.Enum, "Trạng thái"),
            new("gmv", DataTypes.Money, "GMV"),
            new("orders", DataTypes.Integer, "Đơn hàng"),
            new("conversion_rate", DataTypes.Percent, "Tỷ lệ chuyển đổi"),
            new("commission", DataTypes.Money, "Hoa hồng"),
            new("net_profit", DataTypes.Money, "Lợi nhuận ròng"),
            new("created", DataTypes.DateTime, "Ngày tạo"),
        ]),
        [MetricSnapshots] = new(MetricSnapshots, "Chỉ số theo ngày", [
            new("id", DataTypes.Text, "Mã bản ghi"),
            new("sub_tenant_id", DataTypes.Text, "Công ty con"),
            new("period_type", DataTypes.Text, "Kỳ"),
            new("period_start", DataTypes.Date, "Ngày bắt đầu"),
            new("period_end", DataTypes.Date, "Ngày kết thúc"),
            new("revenue", DataTypes.Money, "Doanh thu"),
            new("profit", DataTypes.Money, "Lợi nhuận"),
            new("gmv", DataTypes.Money, "GMV"),
            new("ad_cost", DataTypes.Money, "Chi phí quảng cáo"),
            new("orders", DataTypes.Integer, "Đơn hàng"),
        ]),
        [SubTenants] = new(SubTenants, "Công ty con", [
            new("id", DataTypes.Text, "Mã công ty con"),
            new("name", DataTypes.Text, "Công ty con"),
            new("code", DataTypes.Text, "Mã"),
            new("status", DataTypes.Text, "Trạng thái"),
        ]),
    };

    public static bool IsKnownTable(string? table) => table is not null && Tables.Contains(table);

    public static SystemTable? TryGet(string? table)
        => table is not null && All.TryGetValue(table, out var value) ? value : null;
}
