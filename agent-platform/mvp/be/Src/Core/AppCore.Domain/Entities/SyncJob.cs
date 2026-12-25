using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class SyncJob : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public Guid ConnectionId { get; set; }
        public Guid? DatasetId { get; set; }
        public string JobType { get; set; } = null!;
        public string TriggeredBy { get; set; } = "schedule";
        public string TargetEntity { get; set; } = null!;
        public string Status { get; set; } = "pending";
        public DateTimeOffset? StartedAt { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public int RecordsProcessed { get; set; }
        public int RecordsCreated { get; set; }
        public int RecordsUpdated { get; set; }
        public int RecordsDeleted { get; set; }
        public int ErrorsCount { get; set; }
        public Dictionary<string, object?>? SyncCursorBefore { get; set; }
        public Dictionary<string, object?>? SyncCursorAfter { get; set; }
        public string? ErrorMessage { get; set; }
        public int RetryCount { get; set; }
        public int MaxRetries { get; set; } = 3;
        public string IdempotencyKey { get; set; } = null!;
    }
}
