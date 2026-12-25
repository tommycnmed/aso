using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class DashboardAsset : TenantBaseEntity<Guid>
    {
        public string FileName { get; set; } = null!;

        public string ContentType { get; set; } = null!;

        public long Size { get; set; }

        public string StorageKey { get; set; } = null!;

        public int? Width { get; set; }

        public int? Height { get; set; }
    }
}
