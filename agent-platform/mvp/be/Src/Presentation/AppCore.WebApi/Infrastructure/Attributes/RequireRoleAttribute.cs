using Microsoft.AspNetCore.Http;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace AppCore.WebApi.Infrastructure.Attributes
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class RequireRoleAttribute : Attribute
    {
        public string[] Roles { get; }

        public RequireRoleAttribute(params string[] roles)
        {
            Roles = roles ?? throw new ArgumentNullException(nameof(roles));
            if (roles.Length == 0)
                throw new ArgumentException("At least one role is required", nameof(roles));
        }
    }

    public class RequireRoleFilter : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            var endpoint = context.HttpContext.GetEndpoint();
            var requireRoleAttr = endpoint?.Metadata.GetMetadata<RequireRoleAttribute>();

            if (requireRoleAttr == null)
                return await next(context);

            var user = context.HttpContext.User;
            if (user?.Identity?.IsAuthenticated != true)
                return Results.Unauthorized();

            var userRoles = user.Claims
                .Where(c => c.Type == ClaimTypes.Role || c.Type == "roles")
                .Select(c => c.Value)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (requireRoleAttr.Roles.Any(r => userRoles.Contains(r)))
                return await next(context);

            return Results.Forbid();
        }
    }
}
