using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DynamicDashboard : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public Guid? AppId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string? Icon { get; set; }

        public string Status { get; set; } = "draft";

        public string DraftLayoutJson { get; set; } = "{}";

        public int? PublishedVersion { get; set; }

        public bool HasUnpublishedChanges { get; set; }

        public string? SettingsJson { get; set; }

        public string? LockedBy { get; set; }

        public string? LockedByName { get; set; }

        public DateTimeOffset? LockedAt { get; set; }

        public bool IsTemplate { get; set; }
    }
}
