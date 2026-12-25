using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiCommentaryTask : TenantBaseEntity<Guid>
    {
        public Guid WidgetId { get; set; }

        public Guid? SubTenantId { get; set; }

        public string DepartmentCode { get; set; } = null!;

        public string Frequency { get; set; } = null!;

        public string PeriodKey { get; set; } = null!;

        public DateOnly PeriodFrom { get; set; }

        public DateOnly PeriodTo { get; set; }

        public string Status { get; set; } = "pending";

        public int Attempts { get; set; }

        public DateTimeOffset NextAttemptAt { get; set; }

        public DateTimeOffset? LockedUntil { get; set; }

        public string Trigger { get; set; } = "cron";

        public Guid? CommentaryId { get; set; }

        public string? ErrorCode { get; set; }

        public string? ErrorMessage { get; set; }

        public int? PromptTokens { get; set; }

        public int? CompletionTokens { get; set; }

        public int? DurationMs { get; set; }

        public DateTimeOffset? FinishedAt { get; set; }
    }
}
