using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.WebApi.Infrastructure.Swagger;

public class TagDescriptionDocumentFilter : IDocumentFilter
{
    private static readonly List<(string Name, string Description)> TagDescriptions =
    [
        ("users", "Quản lý người dùng trong tenant: danh sách, chi tiết, tạo/cập nhật/xóa và gán vai trò."),
        ("roles", "Quản lý vai trò (roles) dùng để phân quyền trong tenant."),
        ("sub-tenants", "Quản lý sub-tenant (đơn vị con) trực thuộc tenant."),
        ("channels", "Quản lý kênh tích hợp (channels) trong tenant."),
        ("connections", "Quản lý kết nối (connections) tới hệ thống bên ngoài theo loại connector."),
        ("audit-logs", "Tra cứu nhật ký kiểm toán (audit logs) theo actor, hành động và kết quả.")
    ];

    public void Apply(OpenApiDocument document, DocumentFilterContext context)
    {
        var existingTags = document.Tags.ToList();
        document.Tags.Clear();

        foreach (var (name, description) in TagDescriptions)
        {
            var tag = existingTags.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (tag is null)
            {
                tag = new OpenApiTag { Name = name };
                existingTags.Add(tag);
            }

            tag.Description = description;
            document.Tags.Add(tag);
        }

        foreach (var tag in existingTags.Where(t =>
                     document.Tags.All(x => !string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase))))
        {
            document.Tags.Add(tag);
        }
    }
}
