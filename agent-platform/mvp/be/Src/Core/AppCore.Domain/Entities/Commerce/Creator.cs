using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Commerce
{
    public class Creator : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string Handle { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string GroupName { get; set; } = null!;
        public string Status { get; set; } = "active";
        public decimal Gmv { get; set; }
        public int Orders { get; set; }
        public decimal ConversionRate { get; set; }
        public decimal Commission { get; set; }
        public decimal NetProfit { get; set; }
    }
}
