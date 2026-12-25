using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiChatMessage : TenantBaseEntity<Guid>
    {
        public Guid ThreadId { get; set; }

        public string Role { get; set; } = null!;

        public string Content { get; set; } = null!;

        public string? SnapshotJson { get; set; }

        public DateTimeOffset? SnapshotAtUtc { get; set; }

        public string? Model { get; set; }

        public string? ProviderCode { get; set; }

        public Guid? ReportId { get; set; }

        public int? PromptTokens { get; set; }

        public int? CompletionTokens { get; set; }
    }
}
