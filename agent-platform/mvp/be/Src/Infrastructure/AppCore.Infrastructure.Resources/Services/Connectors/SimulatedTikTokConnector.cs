using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors;

public sealed class SimulatedTikTokConnector : IDataConnector
{
    public string ConnectorType => "tiktok";

    public bool IsSimulated => true;

    public bool IsConfigured => true;

    private static readonly (string Code, string Name)[] Datasets =
    [
        ("products", "Sản phẩm"),
        ("orders", "Đơn hàng"),
        ("creators", "Creator"),
        ("ads_metrics", "Chỉ số quảng cáo"),
    ];

    private static readonly string[] Categories = ["Thời trang", "Làm đẹp", "Gia dụng", "Đồ ăn", "Mẹ & Bé"];

    public Task<ConnectorHealthResult> TestAsync(Connection connection, CancellationToken ct = default)
        => Task.FromResult(new ConnectorHealthResult(
            Success: true,
            Message: "Kết nối TikTok Shop (giả lập) hoạt động bình thường. Nhập cấu hình TikTok trong cấu hình hệ thống (mục Integrations) để dùng API thật.",
            HealthStatus: "healthy",
            ExternalAccountName: connection.ExternalAccountName ?? "TikTok Shop Demo"));

    public Task<IReadOnlyList<DiscoveredDataset>> DiscoverAsync(Connection connection, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DiscoveredDataset>>(
            Datasets.Select(d => new DiscoveredDataset(d.Code, d.Name, "tiktok_entity", d.Code)).ToList());

    public Task<FetchResult> FetchAsync(
        Connection connection,
        DiscoveredDataset dataset,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct = default)
    {
        var rand = new Random(SimulatedSeed.For($"{connection.Id}:{dataset.Code}"));
        var count = Math.Min(maxRows, 30 + rand.Next(60));
        var rows = new List<FetchedRecord>(count);

        for (var i = 0; i < count; i++)
            rows.Add(new FetchedRecord($"{dataset.Code}-{i + 1:D4}", BuildPayload(dataset.Code, i, rand)));

        return Task.FromResult(new FetchResult(rows));
    }

    private static Dictionary<string, object?> BuildPayload(string code, int index, Random rand) => code switch
    {
        "products" => new Dictionary<string, object?>
        {
            ["product_id"] = $"TK-P{index + 1:D4}",
            ["name"] = $"Sản phẩm TikTok {index + 1}",
            ["category"] = Categories[rand.Next(Categories.Length)],
            ["price"] = 99_000 + rand.Next(80) * 1_000,
            ["stock"] = 50 + rand.Next(500),
            ["sold_30d"] = rand.Next(400),
        },
        "orders" => new Dictionary<string, object?>
        {
            ["order_id"] = $"TK-O{index + 1:D4}",
            ["product_id"] = $"TK-P{rand.Next(1, 91):D4}",
            ["quantity"] = 1 + rand.Next(5),
            ["amount"] = (1 + rand.Next(5)) * (99_000 + rand.Next(80) * 1_000),
            ["status"] = new[] { "Chờ xử lý", "Đang giao", "Đã giao", "Hoàn thành" }[rand.Next(4)],
            ["created_at"] = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero).AddHours(index * 7).ToString("yyyy-MM-dd HH:mm"),
        },
        "creators" => new Dictionary<string, object?>
        {
            ["creator_id"] = $"TK-C{index + 1:D3}",
            ["handle"] = $"@creator_demo_{index + 1:D3}",
            ["followers"] = 1_000 + rand.Next(500_000),
            ["gmv"] = 5_000_000 + rand.Next(200) * 500_000,
            ["commission_rate"] = Math.Round(0.05 + rand.NextDouble() * 0.15, 3),
        },
        "ads_metrics" => new Dictionary<string, object?>
        {
            ["date"] = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero).AddDays(index).ToString("yyyy-MM-dd"),
            ["campaign"] = $"Campaign {index % 8 + 1}",
            ["cost"] = 500_000 + rand.Next(50) * 100_000,
            ["gmv"] = 1_500_000 + rand.Next(100) * 200_000,
            ["roas"] = Math.Round(1 + rand.NextDouble() * 4, 2),
        },
        _ => new Dictionary<string, object?>
        {
            ["id"] = $"{code}-{index + 1:D4}",
            ["value"] = rand.Next(1000),
        },
    };
}

internal static class SimulatedSeed
{
    public static int For(string key)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in key)
                hash = hash * 31 + c;
            return hash;
        }
    }
}
