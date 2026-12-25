using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DashboardVersion : TenantBaseEntity<Guid>
    {
        public Guid DashboardId { get; set; }

        public int Version { get; set; }

        public string SnapshotJson { get; set; } = "{}";

        public Guid? PublishedBy { get; set; }

        public DateTimeOffset PublishedAt { get; set; }

        public string? ChangeNote { get; set; }
    }
}
