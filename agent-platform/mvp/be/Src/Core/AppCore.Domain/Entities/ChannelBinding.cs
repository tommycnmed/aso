using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class ChannelBinding : TenantBaseEntity<Guid>
    {
        public Guid ChannelId { get; set; }
        public Guid? ConnectionId { get; set; }
        public string BindingType { get; set; } = null!;
        public Dictionary<string, object?> Config { get; set; } = new();
    }
}
