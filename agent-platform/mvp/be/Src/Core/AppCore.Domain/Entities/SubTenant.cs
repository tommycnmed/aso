using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class SubTenant : TenantBaseEntity<Guid>
    {
        public string Name { get; set; } = null!;
        public string Code { get; set; } = null!;
        public string Status { get; set; } = "Active";
        public bool InheritsFromTenant { get; set; } = true;
        public Dictionary<string, object?>? OverrideConfig { get; set; }

        public string? ShortName { get; set; }
        public string? TaxCode { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }
        public string? Website { get; set; }
        public string? Address { get; set; }
        public string? LogoUrl { get; set; }
        public string? Description { get; set; }
    }
}
