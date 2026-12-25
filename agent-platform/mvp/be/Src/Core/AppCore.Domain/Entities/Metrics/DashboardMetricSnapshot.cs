using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Metrics
{
    public class DashboardMetricSnapshot : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string PeriodType { get; set; } = "daily";
        public DateOnly PeriodStart { get; set; }
        public DateOnly PeriodEnd { get; set; }
        public decimal Revenue { get; set; }
        public decimal Profit { get; set; }
        public decimal Gmv { get; set; }
        public decimal AdCost { get; set; }
        public int Orders { get; set; }
    }
}
