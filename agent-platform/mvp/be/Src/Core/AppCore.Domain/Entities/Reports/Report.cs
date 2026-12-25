using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Reports
{
    public class Report : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string DepartmentCode { get; set; } = null!;

        public string Title { get; set; } = null!;

        public string? Description { get; set; }

        public string? Period { get; set; }

        public string Status { get; set; } = Constants.ReportConstants.Statuses.Draft;

        public string Source { get; set; } = Constants.ReportConstants.Sources.Manual;

        public string? ContentJson { get; set; }

        public int Version { get; set; } = 1;

        public string? CreatedByName { get; set; }
    }
}
