using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class AuditLog : AuditableBaseEntity<Guid>
    {
        public string? TenantId { get; set; }
        public Guid? SubTenantId { get; set; }
        public string Plane { get; set; } = "tenant";
        public string ActorType { get; set; } = "user";
        public string ActorId { get; set; } = null!;
        public string? ActorName { get; set; }
        public string Action { get; set; } = null!;
        public string? ResourceType { get; set; }
        public string? ResourceId { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? RequestId { get; set; }
        public string? CorrelationId { get; set; }
        public Dictionary<string, object?>? InputData { get; set; }
        public Dictionary<string, object?>? OutputData { get; set; }
        public Dictionary<string, object?>? Changes { get; set; }
        public string Result { get; set; } = "success";
        public string? ErrorMessage { get; set; }
        public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
