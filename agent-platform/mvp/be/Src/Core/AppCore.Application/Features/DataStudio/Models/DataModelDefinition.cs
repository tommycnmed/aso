using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record DataModelDefinition
{
    public List<ModelSource> Sources { get; init; } = [];

    public List<ModelJoin> Joins { get; init; } = [];

    public List<ModelStep> Steps { get; init; } = [];

    public List<ModelOutputField> Output { get; init; } = [];

    public ModelRowSecurity? RowSecurity { get; init; }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static DataModelDefinition Parse(string? json)
        => string.IsNullOrWhiteSpace(json)
            ? new DataModelDefinition()
            : JsonSerializer.Deserialize<DataModelDefinition>(json, JsonOptions) ?? new DataModelDefinition();

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

public static class ModelSourceKinds
{
    public const string Dataset = "dataset";

    public const string Table = "table";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Dataset, Table };
}

public sealed record ModelSource
{
    public string Alias { get; init; } = null!;

    public string Kind { get; init; } = ModelSourceKinds.Dataset;

    public Guid DatasetId { get; init; }

    public string? Table { get; init; }

    public List<ModelTableColumn>? Columns { get; init; }
}

public sealed record ModelTableColumn
{
    public string Key { get; init; } = null!;

    public string? Column { get; init; }

    public string? DataType { get; init; }

    public string? DisplayType { get; init; }

    public string? SemanticTag { get; init; }
}

public sealed record ModelJoin
{
    public string Type { get; init; } = "left";

    public string Alias { get; init; } = null!;

    public List<string[]> On { get; init; } = [];
}

public sealed record ModelStep
{
    public string Type { get; init; } = null!;

    public string? Expr { get; init; }

    public ModelCondition? Condition { get; init; }

    public string? Key { get; init; }

    public string? DataType { get; init; }
}

public sealed record ModelCondition
{
    public string? Field { get; init; }

    public string? Op { get; init; }

    public JsonElement? Value { get; init; }

    public string? Logic { get; init; }

    public List<ModelCondition>? Conditions { get; init; }
}

public sealed record ModelOutputField
{
    public string Key { get; init; } = null!;

    public string Role { get; init; } = null!;

    public string? Label { get; init; }

    public string? DataType { get; init; }

    public string? DisplayType { get; init; }

    public string? DefaultAgg { get; init; }

    public string? Format { get; init; }

    public string? SemanticTag { get; init; }

    public bool Hidden { get; init; }

    public bool IsPii { get; init; }
}

public sealed record ModelRowSecurity
{
    public string? SubTenantField { get; init; }

    public string? DepartmentField { get; init; }
}
