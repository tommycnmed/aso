using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DashboardApp : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Icon { get; set; }

        public string? Description { get; set; }

        public string[] DepartmentCodes { get; set; } = Array.Empty<string>();

        public string? AppearanceJson { get; set; }

        public string AccessMode { get; set; } = "sharing";

        public string Status { get; set; } = "draft";

        public int SortOrder { get; set; }
    }
}
