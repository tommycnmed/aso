using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class RolePermission : AuditableBaseEntity<Guid>
    {
        public Guid RoleId { get; set; }
        public Guid PermissionId { get; set; }
        public Guid? ScopeTenantId { get; set; }
        public Guid? ScopeSubTenantId { get; set; }
    }
}
