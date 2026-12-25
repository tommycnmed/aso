using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class UserRole : AuditableBaseEntity<Guid>
    {
        public Guid UserId { get; set; }
        public Guid RoleId { get; set; }
        public Guid? ScopeTenantId { get; set; }
        public Guid? ScopeSubTenantId { get; set; }
        public DateTimeOffset GrantedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
