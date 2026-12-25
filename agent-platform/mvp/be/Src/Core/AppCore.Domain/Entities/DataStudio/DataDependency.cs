using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class DataDependency : TenantBaseEntity<Guid>
    {
        public string SourceType { get; set; } = null!;

        public Guid SourceId { get; set; }

        public string TargetType { get; set; } = null!;

        public Guid TargetId { get; set; }

        public string[]? Fields { get; set; }
    }
}
