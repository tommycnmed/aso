using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors.TikTokShop;

public sealed class TikTokShopConnector : IDataConnector
{
    private static readonly (string Code, string Name)[] SupportedDatasets =
    [
        ("products", "Sản phẩm TikTok"),
        ("orders", "Đơn hàng TikTok"),
    ];

    private readonly TikTokShopApiClient _client;
    private readonly ILogger<TikTokShopConnector> _logger;

    public TikTokShopConnector(TikTokShopApiClient client, ILogger<TikTokShopConnector> logger)
    {
        _client = client;
        _logger = logger;
    }

    public string ConnectorType => "tiktok";

    public bool IsSimulated => false;

    public bool IsConfigured => _client.IsConfigured;

    public async Task<ConnectorHealthResult> TestAsync(Connection connection, CancellationToken ct = default)
    {
        try
        {
            var shop = await _client.GetFirstShopAsync(connection, ct);
            return new ConnectorHealthResult(
                true,
                $"Kết nối TikTok Shop OK — shop '{shop.Name}' ({shop.Region}).",
                "healthy",
                string.IsNullOrWhiteSpace(shop.Name) ? connection.ExternalAccountName : shop.Name);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Kiểm tra kết nối TikTok thất bại (connection {ConnectionId}).", connection.Id);
            return new ConnectorHealthResult(false, $"TikTok: {ex.Message}", "unhealthy");
        }
    }

    public Task<IReadOnlyList<DiscoveredDataset>> DiscoverAsync(Connection connection, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DiscoveredDataset>>(
            SupportedDatasets
                .Select(d => new DiscoveredDataset(d.Code, d.Name, "tiktok_entity", d.Code))
                .ToList());

    public async Task<FetchResult> FetchAsync(
        Connection connection,
        DiscoveredDataset dataset,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct = default)
    {
        var pageToken = CursorValues.GetString(cursor, "page_token");

        var page = dataset.Code switch
        {
            "products" => await _client.SearchProductsAsync(connection, pageToken, ct),
            "orders" => await _client.SearchOrdersAsync(connection, pageToken, ct),
            _ => throw new InvalidOperationException($"TikTok chưa hỗ trợ đồng bộ entity '{dataset.Code}'."),
        };

        var records = page.Records.Take(maxRows).ToList();
        var nextCursor = page.NextPageToken is null
            ? null
            : new Dictionary<string, object?> { ["page_token"] = page.NextPageToken };

        return new FetchResult(records, nextCursor, page.NextPageToken is not null);
    }
}
