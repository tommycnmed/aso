using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DataStudio
{
    public class Metric : TenantBaseEntity<Guid>
    {
        public Guid? ModelId { get; set; }

        public string Code { get; set; } = null!;

        public string Label { get; set; } = null!;

        public string Expression { get; set; } = null!;

        public string? Format { get; set; }

        public string? Description { get; set; }

        public string Status { get; set; } = "active";
    }
}
