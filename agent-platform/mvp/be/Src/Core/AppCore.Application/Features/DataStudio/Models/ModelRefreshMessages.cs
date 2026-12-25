using System;
using System.Collections.Generic;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record DatasetsSyncedMessage
{
    public string TenantId { get; init; } = null!;

    public Guid ConnectionId { get; init; }

    public List<Guid> DatasetIds { get; init; } = [];

    public DateTimeOffset SyncedAt { get; init; }
}

public static class ModelRefreshQueueNames
{
    public const string DatasetsSynced = "dataset-synced-queue";
    public const string DatasetsSyncedConsumerGroup = "appcore-dataset-synced";
}
