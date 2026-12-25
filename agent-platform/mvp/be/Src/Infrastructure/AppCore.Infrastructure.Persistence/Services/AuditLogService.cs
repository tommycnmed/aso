using AppCore.Application.Interfaces;
using AppCore.Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IApplicationUnitOfWork _uow;
    private readonly IAuthenticatedUserService _authenticatedUser;

    public AuditLogService(IApplicationUnitOfWork uow, IAuthenticatedUserService authenticatedUser)
    {
        _uow = uow;
        _authenticatedUser = authenticatedUser;
    }

    public async Task WriteAsync(
        string action,
        string? resourceType = null,
        string? resourceId = null,
        string plane = "tenant",
        string? tenantId = null,
        Dictionary<string, object?>? input = null,
        Dictionary<string, object?>? output = null,
        string result = "success",
        string? errorMessage = null)
    {
        var actorId = string.IsNullOrEmpty(_authenticatedUser.UserId) ? "system" : _authenticatedUser.UserId;
        var actorName = string.IsNullOrEmpty(_authenticatedUser.UserName) ? null : _authenticatedUser.UserName;

        var entry = new AuditLog
        {
            Id = System.Guid.NewGuid(),
            TenantId = tenantId,
            Plane = plane,
            ActorType = "user",
            ActorId = actorId,
            ActorName = actorName,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            InputData = input,
            OutputData = output,
            Result = result,
            ErrorMessage = errorMessage,
            OccurredAt = System.DateTimeOffset.UtcNow
        };

        await _uow.Repository<AuditLog>().AddAsync(entry);
        await _uow.SaveChangesAsync();
    }
}