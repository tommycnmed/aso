using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiCommentaryPlan : TenantBaseEntity<Guid>
    {
        public DateOnly PlanDate { get; set; }

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset? FinishedAt { get; set; }

        public int WidgetsScanned { get; set; }

        public int TasksCreated { get; set; }

        public string? Message { get; set; }
    }
}
