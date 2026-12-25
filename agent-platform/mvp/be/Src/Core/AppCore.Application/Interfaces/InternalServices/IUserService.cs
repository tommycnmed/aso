using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces
{
    public interface IUserService
    {
        Task<BaseResult<object>> GetUserById(string userId);

        Task<BaseResult<object>> GetUserByUsername(string username);

        Task<PagedResponse<object>> GetUsers(
            int pageNumber,
            int pageSize,
            string? search = null,
            string? departmentCode = null,
            Guid? subTenantId = null);

        Task<BaseResult<User>> GetCurrentUserAsync();

        Task<BaseResult<CurrentUserProfile>> ResolveCurrentUserProfileAsync();

        Task<BaseResult<string>> CreateUser(object request);

        Task<BaseResult<bool>> UpdateUser(string userId, object request);

        Task<BaseResult<bool>> DeleteUser(string userId);

        Task<BaseResult<List<string>>> GetUserRoles(string userId);

        Task<BaseResult<bool>> UpdateUserRoles(string userId, List<string> roles);

        Task<BaseResult<bool>> SetUserEnabled(string userId, bool enabled);
    }

    public record CurrentUserProfile
    {
        public User User { get; init; } = null!;

        public Guid? TenantId { get; init; }

        public string? TenantCode { get; init; }
    }
}
