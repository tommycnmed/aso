using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors;

public sealed class SimulatedLarkConnector : IDataConnector
{
    public string ConnectorType => "lark";

    public bool IsSimulated => true;

    public bool IsConfigured => true;

    private static readonly (string Code, string Name)[] Tables =
    [
        ("don_hang", "Đơn hàng"),
        ("san_pham", "Sản phẩm"),
        ("kpi_marketing", "KPI Marketing"),
        ("ton_kho", "Tồn kho"),
    ];

    public Task<ConnectorHealthResult> TestAsync(Connection connection, CancellationToken ct = default)
        => Task.FromResult(new ConnectorHealthResult(
            Success: true,
            Message: "Kết nối Lark Base (giả lập) hoạt động bình thường. Nhập cấu hình Lark trong cấu hình hệ thống (mục Integrations) để dùng API thật.",
            HealthStatus: "healthy",
            ExternalAccountName: connection.ExternalAccountName ?? "Lark Base Demo"));

    public Task<IReadOnlyList<DiscoveredDataset>> DiscoverAsync(Connection connection, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DiscoveredDataset>>(
            Tables.Select(t => new DiscoveredDataset(t.Code, t.Name, "lark_table", $"bitable:{t.Code}")).ToList());

    public Task<FetchResult> FetchAsync(
        Connection connection,
        DiscoveredDataset dataset,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct = default)
    {
        var rand = new Random(SimulatedSeed.For($"{connection.Id}:{dataset.Code}"));
        var count = Math.Min(maxRows, 20 + rand.Next(50));
        var rows = new List<FetchedRecord>(count);

        for (var i = 0; i < count; i++)
            rows.Add(new FetchedRecord($"{dataset.Code}-{i + 1:D4}", BuildPayload(dataset.Code, i, rand)));

        return Task.FromResult(new FetchResult(rows));
    }

    private static Dictionary<string, object?> BuildPayload(string code, int index, Random rand) => code switch
    {
        "don_hang" => new Dictionary<string, object?>
        {
            ["Mã đơn"] = $"LK-{index + 1:D4}",
            ["Khách hàng"] = $"Khách {index + 1:D3}",
            ["Sản phẩm"] = $"SP {(index % 40) + 1:D3}",
            ["Số lượng"] = 1 + rand.Next(10),
            ["Thành tiền"] = (1 + rand.Next(10)) * (120_000 + rand.Next(100) * 1_000),
            ["Trạng thái"] = new[] { "Mới", "Đang xử lý", "Đã giao", "Huỷ" }[rand.Next(4)],
        },
        "san_pham" => new Dictionary<string, object?>
        {
            ["Mã SP"] = $"SP-{index + 1:D3}",
            ["Tên sản phẩm"] = $"Sản phẩm Lark {index + 1}",
            ["Danh mục"] = new[] { "Thời trang", "Làm đẹp", "Gia dụng", "Đồ ăn" }[rand.Next(4)],
            ["Giá bán"] = 120_000 + rand.Next(100) * 1_000,
            ["Tồn kho"] = rand.Next(800),
        },
        "kpi_marketing" => new Dictionary<string, object?>
        {
            ["Tháng"] = $"2026-{index % 6 + 3:D2}",
            ["Kênh"] = new[] { "TikTok Ads", "Facebook", "Google", "Lark nội bộ" }[rand.Next(4)],
            ["Chi phí"] = 2_000_000 + rand.Next(50) * 200_000,
            ["Doanh thu"] = 6_000_000 + rand.Next(100) * 300_000,
            ["ROAS"] = Math.Round(1.2 + rand.NextDouble() * 4, 2),
        },
        "ton_kho" => new Dictionary<string, object?>
        {
            ["Mã SP"] = $"SP-{(index % 40) + 1:D3}",
            ["Kho"] = new[] { "Kho Hà Nội", "Kho HCM", "Kho Đà Nẵng" }[rand.Next(3)],
            ["Số lượng tồn"] = rand.Next(500),
            ["Đơn vị"] = "Cái",
        },
        _ => new Dictionary<string, object?>
        {
            ["ID"] = $"{code}-{index + 1:D4}",
            ["Giá trị"] = rand.Next(1000),
        },
    };
}
