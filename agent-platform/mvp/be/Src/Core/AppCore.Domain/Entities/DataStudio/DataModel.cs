using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class DataModel : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string Status { get; set; } = "draft";

        public string DraftDefinitionJson { get; set; } = "{}";

        public int? PublishedVersion { get; set; }

        public string StorageMode { get; set; } = "virtual";

        public string? RefreshPolicyJson { get; set; }

        public string? PhysicalTable { get; set; }

        public DateTimeOffset? LastRefreshedAt { get; set; }

        public long? RowCount { get; set; }

        public bool IsSystem { get; set; }
    }
}
