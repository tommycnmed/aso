using System;

namespace AppCore.Application.Features.Users;

public record CurrentTenantUserDto
{
    public Guid Id { get; init; }
    public string Email { get; init; } = null!;
    public string FullName { get; init; } = null!;

    public string Role { get; init; } = null!;

    public string? DepartmentCode { get; init; }

    public Guid? SubTenantId { get; init; }

    public Guid? TenantId { get; init; }

    public string? TenantCode { get; init; }
}
