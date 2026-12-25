using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Wrappers;
using System;
using System.Collections.Generic;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record DatasetFieldInfo
{
    public string Key { get; init; } = null!;

    public string JsonPath { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string DataType { get; init; } = null!;

    public string? DisplayType { get; init; }

    public string? Locale { get; init; }

    public string? DateFormat { get; init; }

    public string? TimeZone { get; init; }

    public string OnError { get; init; } = "null";

    public string? DefaultValue { get; init; }

    public string? SemanticTag { get; init; }

    public bool IsPii { get; init; }
}

public sealed record MetricInfo
{
    public string Code { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string Expression { get; init; } = null!;

    public string? Format { get; init; }
}

public sealed record ModelCompileInput
{
    public DataModelDefinition Definition { get; init; } = new();

    public IReadOnlyDictionary<Guid, IReadOnlyList<DatasetFieldInfo>> DatasetFields { get; init; }
        = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>();

    public IReadOnlyList<MetricInfo> Metrics { get; init; } = [];

    public int? ModelVersion { get; init; }

    public string StorageMode { get; init; } = AppCore.Domain.Constants.StorageModes.Virtual;

    public string? PhysicalTable { get; init; }

    public bool UsePhysicalTable => StorageMode == AppCore.Domain.Constants.StorageModes.Materialized
        && !string.IsNullOrWhiteSpace(PhysicalTable);
}

public sealed record QueryExecutionContext
{
    public string TenantId { get; init; } = null!;

    public DateOnly Today { get; init; }

    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public string? SubTenantId { get; init; }

    public IReadOnlyList<string>? DepartmentCodes { get; init; }

    public bool HidePii { get; init; }

    public QueryLimits Limits { get; init; } = new();
}

public sealed record QueryLimits
{
    public int DefaultAggregateRows { get; init; } = 1000;

    public int MaxAggregateRows { get; init; } = 5000;

    public int DefaultDetailRows { get; init; } = 100;

    public int MaxDetailRows { get; init; } = 1000;

    public int MaxBreakdownTop { get; init; } = 50;

    public int MaxFilterValues { get; init; } = 1000;
}

public sealed record CompiledStatement(string Sql, IReadOnlyList<KeyValuePair<string, object>> Parameters);

public sealed record CompiledQuery
{
    public string Mode { get; init; } = null!;

    public CompiledStatement Main { get; init; } = null!;

    public CompiledStatement Count { get; init; } = null!;

    public CompiledStatement? Comparison { get; init; }

    public DateRange? ComparisonRange { get; init; }

    public List<TabularColumn> Columns { get; init; } = [];

    public int Limit { get; init; }

    public List<string> MaskedKeys { get; init; } = [];
}

public sealed class QueryCompileException(ErrorCode code, string message) : Exception(message)
{
    public ErrorCode Code { get; } = code;
}
