using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class DataModelField : TenantBaseEntity<Guid>
    {
        public Guid ModelId { get; set; }

        public int Version { get; set; }

        public string Key { get; set; } = null!;

        public string Label { get; set; } = null!;

        public string DataType { get; set; } = null!;

        public string? DisplayType { get; set; }

        public string Role { get; set; } = null!;

        public string? DefaultAgg { get; set; }

        public string? Format { get; set; }

        public string? SemanticTag { get; set; }

        public bool IsHidden { get; set; }

        public bool IsPii { get; set; }

        public int SortOrder { get; set; }
    }
}
