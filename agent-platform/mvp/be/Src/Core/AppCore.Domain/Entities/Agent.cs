using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class Agent : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public Guid TeamId { get; set; }

        public string? DepartmentCode { get; set; }

        public string Name { get; set; } = null!;
        public string Role { get; set; } = "custom";
        public string AgentType { get; set; } = "department";
        public string? SystemInstruction { get; set; }

        public Guid? ProviderConnectionId { get; set; }

        public string? Model { get; set; }
        public int InstructionVersion { get; set; } = 1;
        public string AutomationLevel { get; set; } = "read_only";
        public bool ApprovalRequired { get; set; } = true;
        public int? MaxDailyActions { get; set; }
        public string? ScheduleCron { get; set; }
        public string Timezone { get; set; } = "UTC";
        public string Status { get; set; } = "active";
        public DateTimeOffset? LastRunAt { get; set; }
    }
}
