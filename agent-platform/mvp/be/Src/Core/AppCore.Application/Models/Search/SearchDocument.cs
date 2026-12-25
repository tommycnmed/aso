using System.Collections.Generic;

namespace AppCore.Application.Models.Search;

public sealed record SearchDocument<T>(string Id, T Payload) where T : class;

public sealed record BulkIndexError(string DocumentId, string? Reason);

public sealed record BulkIndexResult(
	int Total,
	int Succeeded,
	int Failed,
	IReadOnlyCollection<BulkIndexError> Errors);
