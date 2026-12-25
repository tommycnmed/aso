using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class ModelRefreshRun : TenantBaseEntity<Guid>
    {
        public Guid ModelId { get; set; }

        public int Version { get; set; }

        public string Trigger { get; set; } = null!;

        public string Status { get; set; } = "running";

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset? FinishedAt { get; set; }

        public long? RowsWritten { get; set; }

        public long? CastErrors { get; set; }

        public string? ErrorMessage { get; set; }
    }
}
