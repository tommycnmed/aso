using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class DatasetDepartmentAssignment : TenantBaseEntity<Guid>
    {
        public Guid DatasetId { get; set; }

        public string DepartmentCode { get; set; } = null!;
    }
}
