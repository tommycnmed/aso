using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class DataModelVersion : TenantBaseEntity<Guid>
    {
        public Guid ModelId { get; set; }

        public int Version { get; set; }

        public string DefinitionJson { get; set; } = null!;

        public string? CompiledSql { get; set; }

        public Guid? PublishedBy { get; set; }

        public DateTimeOffset PublishedAt { get; set; }

        public string? ChangeNote { get; set; }
    }
}
