using AppCore.Domain.Entities;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public record ConnectorHealthResult(
    bool Success,
    string Message,
    string? HealthStatus = null,
    string? ExternalAccountName = null);

public record DiscoveredDataset(string Code, string Name, string Kind, string? ExternalRef = null);

public record FetchedRecord(string ExternalId, Dictionary<string, object?> Payload);

public record FetchResult(
    IReadOnlyList<FetchedRecord> Records,
    Dictionary<string, object?>? NextCursor = null,
    bool HasMore = false);

public interface IDataConnector
{
    string ConnectorType { get; }

    bool IsSimulated { get; }

    bool IsConfigured { get; }

    Task<ConnectorHealthResult> TestAsync(Connection connection, CancellationToken ct = default);

    Task<IReadOnlyList<DiscoveredDataset>> DiscoverAsync(Connection connection, CancellationToken ct = default);

    Task<FetchResult> FetchAsync(
        Connection connection,
        DiscoveredDataset dataset,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct = default);
}
