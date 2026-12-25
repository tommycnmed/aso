using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Masters;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class UserService : IUserService
{
    private readonly IApplicationUnitOfWork _uow;
    private readonly IAuthenticatedUserService _authenticatedUser;
    private readonly ApplicationDbContext _db;
    private readonly IMasterUnitOfWork _masterUow;

    public UserService(
        IApplicationUnitOfWork uow,
        IAuthenticatedUserService authenticatedUser,
        ApplicationDbContext db,
        IMasterUnitOfWork masterUow)
    {
        _uow = uow;
        _authenticatedUser = authenticatedUser;
        _db = db;
        _masterUow = masterUow;
    }

    public Task<BaseResult<User>> GetCurrentUserAsync()
    {
        var username = _authenticatedUser.UserName;
        if (string.IsNullOrWhiteSpace(username))
            return Task.FromResult(BaseResult<User>.Failure(
                new Error(ErrorCode.UserNotFound, "Không xác định được người dùng hiện tại.")));

        var user = _uow.Repository<User>()
            .GetFirstOrDefault(x => !x.IsDeleted && (x.ExternalUserId == username || x.Email == username));

        return Task.FromResult(user is null
            ? BaseResult<User>.Failure(new Error(ErrorCode.UserNotFound, "Không tìm thấy hồ sơ người dùng trong tenant hiện tại."))
            : BaseResult<User>.Ok(user));
    }

    public async Task<BaseResult<CurrentUserProfile>> ResolveCurrentUserProfileAsync()
    {
        var username = _authenticatedUser.UserName;
        if (string.IsNullOrWhiteSpace(username))
            return BaseResult<CurrentUserProfile>.Failure(
                new Error(ErrorCode.UserNotFound, "Không xác định được người dùng hiện tại."));

        var user = _uow.Repository<User>()
            .GetFirstOrDefault(x => !x.IsDeleted && (x.ExternalUserId == username || x.Email == username));

        if (user is null)
        {
            user = _db.Users.AsNoTracking()
                .Where(x => !x.IsDeleted && (x.ExternalUserId == username || x.Email == username))
                .OrderBy(x => x.Created)
                .FirstOrDefault();
        }

        if (user is null)
            return BaseResult<CurrentUserProfile>.Failure(
                new Error(ErrorCode.UserNotFound, "Không tìm thấy hồ sơ người dùng trong tenant hiện tại."));

        var tenant = Guid.TryParse(user.TenantId, out var tenantId)
            ? await _masterUow.Repository<Tenant>().GetByIdAsync(tenantId)
            : null;

        return BaseResult<CurrentUserProfile>.Ok(new CurrentUserProfile
        {
            User = user,
            TenantId = tenant is { IsDeleted: false } ? tenant.Id : null,
            TenantCode = tenant is { IsDeleted: false } ? tenant.Code : null,
        });
    }

    public async Task<BaseResult<object>> GetUserById(string userId)
    {
        var repo = _uow.Repository<User>();
        var user = await repo.GetByIdAsync(Guid.Parse(userId));
        return BaseResult<object>.Ok(user ?? new object());
    }

    public async Task<BaseResult<object>> GetUserByUsername(string username)
    {
        var repo = _uow.Repository<User>();
        var user = repo.GetFirstOrDefault(x => x.Email == username);
        return BaseResult<object>.Ok(user ?? new object());
    }

    public async Task<PagedResponse<object>> GetUsers(
        int pageNumber,
        int pageSize,
        string? search = null,
        string? departmentCode = null,
        Guid? subTenantId = null)
    {
        var repo = _uow.Repository<User>();
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var dept = string.IsNullOrWhiteSpace(departmentCode) ? null : departmentCode.Trim();

        var filter = (System.Linq.Expressions.Expression<Func<User, bool>>)(x => !x.IsDeleted
            && (term == null || x.Email.Contains(term) || x.FullName.Contains(term))
            && (dept == null || x.DepartmentCode == dept)
            && (subTenantId == null || x.SubTenantId == subTenantId));

        var paged = await repo.GetPagedListAsync<User>(
            filter: filter,
            orderBy: q => q.OrderBy(x => x.FullName),
            pageIndex: pageNumber,
            pageSize: pageSize);

        return new PagedResponse<object>
        {
            Success = true,
            Data = paged.Data.Cast<object>().ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalItems = paged.TotalItems,
            TotalPages = paged.TotalPages
        };
    }

    public async Task<BaseResult<string>> CreateUser(object request)
    {
        var user = request as User ?? new User();
        user.Id = Guid.NewGuid();
        user.IsActive = true;
        await _uow.Repository<User>().AddAsync(user);
        await _uow.SaveChangesAsync();
        return BaseResult<string>.Ok(user.Id.ToString());
    }

    public async Task<BaseResult<bool>> UpdateUser(string userId, object request)
    {
        var repo = _uow.Repository<User>();
        var existing = await repo.GetByIdAsync(Guid.Parse(userId));
        if (existing is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "User not found"));

        if (request is User updated)
        {
            existing.FullName = updated.FullName;
            existing.Email = updated.Email;
            existing.SubTenantId = updated.SubTenantId;
            existing.DepartmentCode = updated.DepartmentCode;
            existing.Role = updated.Role;
            existing.IsActive = updated.IsActive;
            await repo.UpdateAsync(existing);
        }

        await _uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }

    public async Task<BaseResult<bool>> DeleteUser(string userId)
    {
        var repo = _uow.Repository<User>();
        var existing = await repo.GetByIdAsync(Guid.Parse(userId));
        if (existing is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "User not found"));

        await repo.SoftDeleteAsync(existing, "system");
        await _uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }

    public async Task<BaseResult<List<string>>> GetUserRoles(string userId)
    {
        var userRoles = await _uow.Repository<UserRole>()
            .GetQueryable(x => x.UserId == Guid.Parse(userId))
            .Join(_uow.Repository<Role>().GetQueryable(), ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .ToListAsync();
        return BaseResult<List<string>>.Ok(userRoles);
    }

    public async Task<BaseResult<bool>> UpdateUserRoles(string userId, List<string> roles)
    {
        var repo = _uow.Repository<UserRole>();
        var existing = await repo.GetQueryable(x => x.UserId == Guid.Parse(userId)).ToListAsync();
        foreach (var ur in existing)
            await repo.DeleteAsync(ur);

        var roleRepo = _uow.Repository<Role>();
        var allRoles = await roleRepo.GetAllAsync();
        foreach (var roleName in roles)
        {
            var role = allRoles.FirstOrDefault(r => r.Name == roleName);
            if (role is null) continue;
            await repo.AddAsync(new UserRole { UserId = Guid.Parse(userId), RoleId = role.Id, GrantedAt = DateTimeOffset.UtcNow });
        }

        await _uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }

    public async Task<BaseResult<bool>> SetUserEnabled(string userId, bool enabled)
    {
        var repo = _uow.Repository<User>();
        var existing = await repo.GetByIdAsync(Guid.Parse(userId));
        if (existing is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "User not found"));

        existing.IsActive = enabled;
        await repo.UpdateAsync(existing);
        await _uow.SaveChangesAsync();
        return BaseResult<bool>.Ok(true);
    }
}
