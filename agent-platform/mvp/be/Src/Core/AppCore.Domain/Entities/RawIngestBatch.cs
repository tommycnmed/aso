using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class RawIngestBatch : TenantBaseEntity<Guid>
    {
        public Guid DatasetId { get; set; }

        public Guid ConnectionId { get; set; }

        public int Version { get; set; }

        public int RecordCount { get; set; }

        public DateTimeOffset ReceivedAt { get; set; }
    }
}
