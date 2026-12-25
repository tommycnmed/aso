using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class ConnectorRequestLog : TenantBaseEntity<Guid>
    {
        public Guid ConnectionId { get; set; }

        public string Method { get; set; } = null!;

        public string Path { get; set; } = null!;

        public int? StatusCode { get; set; }

        public string? ResultCode { get; set; }

        public string? ErrorMessage { get; set; }

        public bool Success { get; set; }

        public int DurationMs { get; set; }

        public DateTimeOffset RequestedAt { get; set; }
    }
}
