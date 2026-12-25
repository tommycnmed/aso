using System;

namespace AppCore.Domain.Common
{
    public class TenantBaseEntity<TKey> : AuditableBaseEntity<TKey>
    {
        public string TenantId { get; set; } = null!;
    }

    public class TenantBaseEntity: TenantBaseEntity<Guid>
    {
    }
}
