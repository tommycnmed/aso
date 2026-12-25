using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DashboardFilter : TenantBaseEntity<Guid>
    {
        public Guid DashboardId { get; set; }

        public string Key { get; set; } = null!;

        public string Label { get; set; } = null!;

        public string FilterType { get; set; } = null!;

        public string? OptionsSourceJson { get; set; }

        public string? DefaultValueJson { get; set; }

        public string[] DependsOn { get; set; } = Array.Empty<string>();

        public bool IsRequired { get; set; }

        public string Placement { get; set; } = "bar";

        public string? MappingsJson { get; set; }

        public int SortOrder { get; set; }
    }
}
