using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class Channel : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string ChannelType { get; set; } = null!;
        public string Name { get; set; } = null!;
        public Dictionary<string, object?> Config { get; set; } = new();
        public string Status { get; set; } = "active";
    }
}
