using AppCore.Application.Features.DataStudio.Query;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface IModelQueryExecutor
{
    Task<ModelQueryRows> ExecuteAsync(CompiledQuery query, TimeSpan timeout, CancellationToken cancellationToken = default);

    Task<List<object?[]>> ExecuteStatementAsync(CompiledStatement statement, TimeSpan timeout, CancellationToken cancellationToken = default);
}

public sealed record ModelQueryRows(List<object?[]> Rows, long? Total, List<object?[]>? ComparisonRows);

public sealed class ModelQueryTimeoutException(string message, Exception? inner = null) : Exception(message, inner);
