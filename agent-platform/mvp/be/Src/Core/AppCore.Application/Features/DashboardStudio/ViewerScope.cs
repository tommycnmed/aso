using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio;

public sealed record ViewerScope(
    Guid? UserId,
    bool IsTenantAdmin,
    Guid? SubTenantId,
    IReadOnlyList<string> DepartmentCodes,
    IReadOnlyList<string> SystemRoles);

internal static class ViewerScopeResolver
{
    public static async Task<ViewerScope> ResolveAsync(IUserService userService, IAuthenticatedUserService authenticatedUser,
        IApplicationUnitOfWork uow, CancellationToken ct)
    {
        var roles = await authenticatedUser.GetUserRoles();
        var isAdmin = roles.Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);

        var me = await userService.GetCurrentUserAsync();
        var user = me.Success ? me.Data : null;
        if (user is null)
            return new ViewerScope(null, isAdmin, null, [], roles);

        var departments = new List<string>();
        if (DepartmentEnums.Normalize(user.DepartmentCode) is { } primary)
            departments.Add(primary);
        var extra = await uow.Repository<UserDepartmentMembership>()
            .GetQueryable(x => x.UserId == user.Id && !x.IsDeleted)
            .Select(x => x.DepartmentCode)
            .ToListAsync(ct);
        departments.AddRange(extra.Select(DepartmentEnums.Normalize).OfType<string>());

        return new ViewerScope(user.Id, isAdmin, user.SubTenantId, departments.Distinct().ToList(), roles);
    }
}
