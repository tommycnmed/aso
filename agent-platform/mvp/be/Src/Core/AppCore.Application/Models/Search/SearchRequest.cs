using System.Collections.Generic;

namespace AppCore.Application.Models.Search;

public sealed class SearchRequest
{
    public string IndexName { get; init; } = string.Empty;

    public string? Query { get; init; }

    public IReadOnlyDictionary<string, string>? Filters { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
