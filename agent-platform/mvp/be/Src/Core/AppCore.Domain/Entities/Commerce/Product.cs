using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Commerce
{
    public class Product : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string Sku { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string Category { get; set; } = null!;
        public decimal Gmv { get; set; }
        public decimal Revenue { get; set; }
        public int Orders { get; set; }
        public decimal ConversionRate { get; set; }
        public decimal Profit { get; set; }
        public decimal TrendPct { get; set; }
    }
}
