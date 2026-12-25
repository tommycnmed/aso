using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class AgentTeam : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string? DepartmentCode { get; set; }

        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public Guid? ManagementAgentId { get; set; }

        public Guid? ProviderConnectionId { get; set; }

        public string? Model { get; set; }

        public string? SystemInstruction { get; set; }

        public string Status { get; set; } = "active";

        public int MaxDelegationDepth { get; set; } = 2;
        public decimal? DefaultBudgetLimit { get; set; }
        public decimal? AutoApprovalThreshold { get; set; }
    }
}
