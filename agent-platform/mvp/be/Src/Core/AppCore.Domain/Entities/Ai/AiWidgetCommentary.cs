using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiWidgetCommentary : TenantBaseEntity<Guid>
    {
        public string WidgetKey { get; set; } = null!;

        public Guid? WidgetId { get; set; }

        public string? Frequency { get; set; }

        public string? PeriodKey { get; set; }

        public DateOnly? PeriodFrom { get; set; }

        public DateOnly? PeriodTo { get; set; }

        public string? ContentJson { get; set; }

        public string? HistoryJson { get; set; }

        public Guid? ConnectionId { get; set; }

        public string? ProviderCode { get; set; }

        public int? ModelVersion { get; set; }

        public int? WidgetVersion { get; set; }

        public Guid? SubTenantId { get; set; }

        public string? DepartmentCode { get; set; }

        public string PeriodType { get; set; } = "30d";

        public string Commentary { get; set; } = null!;

        public string? SnapshotJson { get; set; }

        public DateTimeOffset? SnapshotAtUtc { get; set; }

        public string? Model { get; set; }

        public DateTimeOffset GeneratedAtUtc { get; set; }
    }
}
