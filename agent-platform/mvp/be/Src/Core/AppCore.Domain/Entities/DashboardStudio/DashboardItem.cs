using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DashboardItem : TenantBaseEntity<Guid>
    {
        public Guid DashboardId { get; set; }

        public Guid? ParentItemId { get; set; }

        public string? TabKey { get; set; }

        public string ItemType { get; set; } = null!;

        public Guid? WidgetId { get; set; }

        public string? ElementType { get; set; }

        public string? ConfigJson { get; set; }

        public string LayoutJson { get; set; } = "{}";

        public string? VisibilityJson { get; set; }

        public int SortOrder { get; set; }
    }
}
