using System.Collections.Generic;

namespace AppCore.Application.Interfaces.InternalServices;

public sealed class EntityChangedMessage
{
    public string EntityName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public List<string> Ids { get; set; } = new();
    public string? TenantIdentifier { get; set; }
    public long EventTimestamp { get; set; }
    public int RetryCount { get; set; }
}