using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class MenuNode : TenantBaseEntity<Guid>
    {
        public Guid AppId { get; set; }

        public Guid? ParentId { get; set; }

        public short Level { get; set; } = 1;

        public string NodeType { get; set; } = null!;

        public string Title { get; set; } = null!;

        public string? Icon { get; set; }

        public Guid? DashboardId { get; set; }

        public Guid? FormId { get; set; }

        public string? Url { get; set; }

        public int SortOrder { get; set; }

        public bool IsVisible { get; set; } = true;
    }
}
