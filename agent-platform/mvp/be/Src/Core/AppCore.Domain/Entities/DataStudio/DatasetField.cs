using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class DatasetField : TenantBaseEntity<Guid>
    {
        public Guid DatasetId { get; set; }

        public string Key { get; set; } = null!;

        public string JsonPath { get; set; } = null!;

        public string Label { get; set; } = null!;

        public string DataType { get; set; } = null!;

        public string? DisplayType { get; set; }

        public string? ParseOptionsJson { get; set; }

        public string? EnumMapJson { get; set; }

        public string? OptionColorsJson { get; set; }

        public string OnError { get; set; } = "null";

        public string? DefaultValue { get; set; }

        public string? SemanticTag { get; set; }

        public bool IsPii { get; set; }

        public decimal? ValidRatio { get; set; }

        public int SortOrder { get; set; }

        public string Status { get; set; } = "active";
    }
}
