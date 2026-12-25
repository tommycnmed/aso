using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class RawIngestRecord : TenantBaseEntity<Guid>
    {
        public Guid DatasetId { get; set; }

        public Guid ConnectionId { get; set; }

        public string ExternalId { get; set; } = null!;

        public Guid? BatchId { get; set; }

        public Dictionary<string, object?> Payload { get; set; } = null!;

        public DateTimeOffset ReceivedAt { get; set; }

        public bool Processed { get; set; }

        public DateTimeOffset? ProcessedAt { get; set; }

        public string? ErrorMessage { get; set; }
    }
}
