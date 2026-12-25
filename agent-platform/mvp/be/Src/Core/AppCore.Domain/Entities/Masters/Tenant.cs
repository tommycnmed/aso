using AppCore.Domain.Common;
using System;
using System.Collections.Generic;

namespace AppCore.Domain.Entities.Masters
{
    public class Tenant : AuditableBaseEntity<Guid>
    {
        public string Name { get; set; } = null!;
        public string Code { get; set; } = null!;
        public string Plan { get; set; } = "Free";
        public string Status { get; set; } = "Active";
        public DateTimeOffset? PlanExpiresAt { get; set; }
        public string DefaultCurrency { get; set; } = "VND";
        public string Timezone { get; set; } = "Asia/Ho_Chi_Minh";
        public int MaxSubTenants { get; set; } = 5;
        public long ApiRequestsPerDay { get; set; } = 10000;
        public long LlmTokensPerMonth { get; set; } = 5_000_000;
        public int StorageGb { get; set; } = 50;
        public Dictionary<string, object?> FeatureFlags { get; set; } = new();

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
