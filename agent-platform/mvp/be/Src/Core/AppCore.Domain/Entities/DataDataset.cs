using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class DataDataset : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public Guid ConnectionId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string Kind { get; set; } = null!;

        public string? ExternalRef { get; set; }

        public string[]? Columns { get; set; }

        public int RowCount { get; set; }

        public DateTimeOffset? LastSyncedAt { get; set; }

        public string LastSyncStatus { get; set; } = "pending";

        public bool IsEnabled { get; set; } = true;
    }
}
