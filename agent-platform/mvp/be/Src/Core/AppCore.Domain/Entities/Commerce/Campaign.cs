using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Commerce
{
    public class Campaign : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string Name { get; set; } = null!;
        public decimal Budget { get; set; }
        public decimal Cost { get; set; }
        public decimal Gmv { get; set; }
        public decimal Roas { get; set; }
        public decimal Roi { get; set; }
        public decimal Profit { get; set; }
        public string Status { get; set; } = "draft";
    }
}
