using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Reports
{
    public class ReportShare : TenantBaseEntity<Guid>
    {
        public Guid ReportId { get; set; }

        public string FromDepartmentCode { get; set; } = null!;

        public string ToDepartmentCode { get; set; } = null!;

        public string Status { get; set; } = Constants.ReportConstants.ShareStatuses.Pending;

        public string? Message { get; set; }

        public string? SentByName { get; set; }

        public DateTimeOffset SentAtUtc { get; set; }

        public int SentVersion { get; set; }

        public string? ReviewedByName { get; set; }

        public Guid? ReviewedByUserId { get; set; }

        public DateTimeOffset? ReviewedAtUtc { get; set; }

        public string? ReviewNote { get; set; }

        public string? RejectReason { get; set; }
    }
}
