using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record QuerySpec
{
    public string? Model { get; init; }

    public string? Mode { get; init; }

    public List<QueryDimension> Dimensions { get; init; } = [];

    public QueryBreakdown? Breakdown { get; init; }

    public List<QueryMeasure> Measures { get; init; } = [];

    public List<QueryFilter> Filters { get; init; } = [];

    public List<QuerySort> Sort { get; init; } = [];

    public int? Limit { get; init; }

    public int? Offset { get; init; }

    public QueryComparison? Comparison { get; init; }
}

public sealed record QueryDimension
{
    public string Field { get; init; } = null!;

    public string? Grain { get; init; }
}

public sealed record QueryBreakdown
{
    public string Field { get; init; } = null!;

    public int? Top { get; init; }

    public string? OthersLabel { get; init; }
}

public sealed record QueryMeasure
{
    public string? Field { get; init; }

    public string? Agg { get; init; }

    public string? Metric { get; init; }

    public string? Key { get; init; }
}

public sealed record QueryFilter
{
    public string Field { get; init; } = null!;

    public string Op { get; init; } = null!;

    public JsonElement? Value { get; init; }
}

public sealed record QuerySort
{
    public string Field { get; init; } = null!;

    public string? Dir { get; init; }
}

public sealed record QueryComparison
{
    public string Type { get; init; } = "previous_period";

    public string? TimeField { get; init; }
}

public static class FilterOperators
{
    public const string Eq = "eq";
    public const string Neq = "neq";
    public const string In = "in";
    public const string NotIn = "not_in";
    public const string Contains = "contains";
    public const string StartsWith = "starts_with";
    public const string Gt = "gt";
    public const string Gte = "gte";
    public const string Lt = "lt";
    public const string Lte = "lte";
    public const string Between = "between";
    public const string IsNull = "is_null";
    public const string NotNull = "not_null";
    public const string Relative = "relative";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Eq, Neq, In, NotIn, Contains, StartsWith, Gt, Gte, Lt, Lte, Between, IsNull, NotNull, Relative,
    };
}

public static class QueryModes
{
    public const string Aggregate = "aggregate";
    public const string Rows = "rows";
}

public sealed record TabularResult
{
    public List<TabularColumn> Columns { get; init; } = [];

    public List<object?[]> Rows { get; init; } = [];

    public long? Total { get; init; }

    public TabularComparison? Comparison { get; init; }

    public TabularMeta Meta { get; init; } = new();
}

public sealed record TabularColumn
{
    public string Key { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string Type { get; init; } = null!;

    public string Role { get; init; } = null!;

    public string? Format { get; init; }

    public string? DisplayType { get; init; }
}

public sealed record TabularComparison
{
    public DateOnly From { get; init; }

    public DateOnly To { get; init; }

    public List<object?[]> Rows { get; init; } = [];
}

public sealed record TabularMeta
{
    public int? ModelVersion { get; init; }

    public bool Cached { get; init; }

    public DateTimeOffset GeneratedAt { get; init; }

    public bool Truncated { get; init; }

    public bool Pivoted { get; init; }

    public long DurationMs { get; init; }
}
