using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiProviderConnection : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string? DepartmentCode { get; set; }

        public string Label { get; set; } = null!;

        public string ProviderCode { get; set; } = null!;

        public string? BaseUrl { get; set; }

        public string? ApiKeyCipher { get; set; }

        public string? ApiKeyHint { get; set; }

        public string? DefaultModel { get; set; }

        public bool IsEnabled { get; set; } = true;

        public DateTimeOffset? LastTestedAtUtc { get; set; }

        public string? LastTestStatus { get; set; }

        public string? LastTestMessage { get; set; }
    }
}