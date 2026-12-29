using AppCore.Application.Wrappers;
using AppCore.WebApi.Infrastructure.Attributes;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System;
using System.Linq;

namespace AppCore.WebApi.Infrastructure.Swagger;

public class EndpointDescriptionOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var roles = ResolveRequiredRoles(context);

        if (roles.Length > 0)
        {
            var roleText = $"**Yêu cầu quyền:** {string.Join(" hoặc ", roles.Select(r => $"`{r}`"))}";
            operation.Description = string.IsNullOrWhiteSpace(operation.Description)
                ? roleText
                : $"{operation.Description}\n\n{roleText}";

            AddResponse(operation, "401", "Chưa xác thực — thiếu hoặc không hợp lệ Bearer token.");
            AddResponse(operation, "403", $"Không đủ quyền truy cập — yêu cầu quyền: {string.Join(", ", roles)}.");
        }

        var parameters = context.ApiDescription.ParameterDescriptions;

        if (parameters.Any(p => p.Source == BindingSource.Body))
            AddResponse(operation, "400", "Dữ liệu không hợp lệ (lỗi validation).", context);

        if (parameters.Any(p => p.Source == BindingSource.Path))
            AddResponse(operation, "404", "Không tìm thấy tài nguyên với ID tương ứng.");

        AddResponse(operation, "500", "Lỗi hệ thống.");
    }

    private static string[] ResolveRequiredRoles(OperationFilterContext context)
    {
        var fromMetadata = context.ApiDescription.ActionDescriptor?.EndpointMetadata
            ?.OfType<RequireRoleAttribute>()
            .SelectMany(a => a.Roles)
            .Distinct()
            .ToArray();

        if (fromMetadata is { Length: > 0 })
            return fromMetadata;

        var fromMethod = context.MethodInfo?
            .GetCustomAttributes(typeof(RequireRoleAttribute), inherit: false)
            .OfType<RequireRoleAttribute>()
            .SelectMany(a => a.Roles)
            .Distinct()
            .ToArray();

        return fromMethod ?? [];
    }

    private static void AddResponse(OpenApiOperation operation, string statusCode, string description, OperationFilterContext? context = null)
    {
        if (operation.Responses.ContainsKey(statusCode))
            return;

        var response = new OpenApiResponse { Description = description };

        if (context is not null)
        {
            response.Content["application/json"] = new OpenApiMediaType
            {
                Schema = context.SchemaGenerator.GenerateSchema(typeof(BaseResult), context.SchemaRepository)
            };
        }

        operation.Responses[statusCode] = response;
    }
}
