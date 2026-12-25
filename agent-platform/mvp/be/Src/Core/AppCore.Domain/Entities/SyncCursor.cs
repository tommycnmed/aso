using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class SyncCursor : TenantBaseEntity<Guid>
    {
        public Guid ConnectionId { get; set; }
        public string TargetEntity { get; set; } = null!;
        public Dictionary<string, object?>? CursorValue { get; set; }
        public DateTimeOffset? LastSyncAt { get; set; }
        public string? LastSyncStatus { get; set; }
    }
}
