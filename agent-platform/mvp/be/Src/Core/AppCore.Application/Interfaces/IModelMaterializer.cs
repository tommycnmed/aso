using AppCore.Application.Wrappers;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public sealed record ModelRefreshOutcome(Guid RunId, Guid ModelId, int Version, long RowsWritten, string PhysicalTable);

public interface IModelMaterializer
{
    Task<BaseResult<ModelRefreshOutcome>> RefreshAsync(Guid modelId, string trigger, CancellationToken ct = default);

    Task<int> RefreshDependentsAsync(IReadOnlyCollection<Guid> datasetIds, string trigger, CancellationToken ct = default);
}
