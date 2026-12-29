using AppCore.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Services;

public class AuthenticatedUserService : IAuthenticatedUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuthenticatedUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string UserId => 
        _httpContextAccessor.HttpContext?.User.FindFirstValue("sub") 
        ?? _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? string.Empty;
    
    public string UserName => 
        _httpContextAccessor.HttpContext?.User.FindFirstValue("preferred_username") 
        ?? _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Name)
        ?? string.Empty;

    public Task<List<string>> GetUserRoles()
    {
        var roles = _httpContextAccessor.HttpContext?.User.FindAll(c => c.Type == ClaimTypes.Role || c.Type == "roles")
            .Select(c => c.Value)
            .Distinct()
            .ToList() ?? new List<string>();
        
        return Task.FromResult(roles);
    }
}
