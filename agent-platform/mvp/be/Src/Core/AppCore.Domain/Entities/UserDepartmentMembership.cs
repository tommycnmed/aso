using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class UserDepartmentMembership : AuditableBaseEntity<Guid>
    {
        public Guid UserId { get; set; }
        public string DepartmentCode { get; set; } = null!;
        public bool IsPrimary { get; set; }
    }
}
