using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class ConnectorAuthState : AuditableBaseEntity<Guid>
    {
        public string TenantId { get; set; } = null!;

        public Guid ConnectionId { get; set; }

        public string ConnectorType { get; set; } = null!;

        public string State { get; set; } = null!;

        public DateTimeOffset ExpiresAt { get; set; }

        public DateTimeOffset? UsedAt { get; set; }
    }
}
