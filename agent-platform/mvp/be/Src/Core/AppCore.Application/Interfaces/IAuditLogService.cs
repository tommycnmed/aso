using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface IAuditLogService
{
    Task WriteAsync(
        string action,
        string? resourceType = null,
        string? resourceId = null,
        string plane = "tenant",
        string? tenantId = null,
        Dictionary<string, object?>? input = null,
        Dictionary<string, object?>? output = null,
        string result = "success",
        string? errorMessage = null);
}