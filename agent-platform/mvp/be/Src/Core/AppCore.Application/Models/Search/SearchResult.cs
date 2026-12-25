using System.Collections.Generic;

namespace AppCore.Application.Models.Search;

public sealed record SearchResult<T>(IReadOnlyList<T> Items, long Total, int Page, int PageSize);
