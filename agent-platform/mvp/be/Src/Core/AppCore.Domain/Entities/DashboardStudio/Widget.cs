using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class Widget : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string WidgetType { get; set; } = null!;

        public Guid? ModelId { get; set; }

        public string? QueryJson { get; set; }

        public string? VisualJson { get; set; }

        public string? InteractionsJson { get; set; }

        public string Status { get; set; } = "draft";

        public int Version { get; set; } = 1;

        public string? ThumbnailUrl { get; set; }

        public string[] Tags { get; set; } = Array.Empty<string>();
    }
}
