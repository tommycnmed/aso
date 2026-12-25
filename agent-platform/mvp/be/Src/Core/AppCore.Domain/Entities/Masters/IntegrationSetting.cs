using AppCore.Domain.Common;
using System;

namespace AppCore.Domain.Entities.Masters
{
    public class IntegrationSetting : AuditableBaseEntity
    {
        public string Key { get; set; } = default!;

        public string ValueJson { get; set; } = "{}";
    }
}
