using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class Connection : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string Name { get; set; } = null!;
        public string ConnectorType { get; set; } = null!;
        public string CredentialRef { get; set; } = null!;
        public string? SourceToken { get; set; }
        public bool? IncludeSheets { get; set; }
        public string? ExternalAccountName { get; set; }
        public string? AccessTokenEncrypted { get; set; }
        public string? RefreshTokenEncrypted { get; set; }
        public DateTimeOffset? TokenExpiresAt { get; set; }
        public string[]? Scopes { get; set; }
        public bool SyncEnabled { get; set; } = true;
        public int SyncFrequencyMinutes { get; set; } = 60;
        public DateTimeOffset? LastSyncAt { get; set; }
        public string LastSyncStatus { get; set; } = "pending";
        public string HealthStatus { get; set; } = "unknown";
        public DateTimeOffset? LastHealthCheckAt { get; set; }
    }
}
