using AppCore.Application.Features.DataStudio.Query;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AppCore.Application.Features.DashboardStudio.Dashboards;

public sealed record DashboardSnapshot
{
    public int Version { get; init; }

    public DateTimeOffset PublishedAt { get; init; }

    public DashboardDraft Draft { get; init; } = new();

    public Dictionary<Guid, SnapshotWidget> Widgets { get; init; } = [];

    public Dictionary<Guid, int> Models { get; init; } = [];

    public static DashboardSnapshot Parse(string json)
        => JsonSerializer.Deserialize<DashboardSnapshot>(json, DashboardDraft.JsonOptions) ?? new DashboardSnapshot();

    public string ToJson() => JsonSerializer.Serialize(this, DashboardDraft.JsonOptions);
}

public sealed record SnapshotWidget
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string WidgetType { get; init; } = null!;
    public int Version { get; init; }
    public Guid? ModelId { get; init; }
    public QuerySpec? Query { get; init; }
    public JsonElement? Visual { get; init; }
    public JsonElement? Interactions { get; init; }
}
