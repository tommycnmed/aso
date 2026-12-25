using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public record SyncRunRequest(
    Guid ConnectionId,
    IReadOnlyList<Guid>? DatasetIds = null,
    string TriggeredBy = "schedule");

public record SyncRunSummary(
    IReadOnlyList<Guid> JobIds,
    int RecordsProcessed,
    int DatasetsSynced,
    bool Success);

public interface ISyncRunner
{
    Task<SyncRunSummary> RunAsync(SyncRunRequest request, CancellationToken ct = default);
}
