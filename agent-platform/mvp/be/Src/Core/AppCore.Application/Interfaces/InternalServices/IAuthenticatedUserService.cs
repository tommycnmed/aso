using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces
{
    public interface IAuthenticatedUserService
    {
        string UserId { get; }
        string UserName { get; }
        Task<List<string>> GetUserRoles();
    }
}
