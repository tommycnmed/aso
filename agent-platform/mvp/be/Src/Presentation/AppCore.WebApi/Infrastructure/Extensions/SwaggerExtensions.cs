using AppCore.WebApi.Infrastructure.Swagger;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;
using System;
using System.IO;
using System.Reflection;

namespace AppCore.WebApi.Infrastructure.Extensions;

public static class SwaggerExtensions
{
    public static IApplicationBuilder UseCustomSwagger(this IApplicationBuilder app)
    {
        app.UseSwagger();

        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "AppCore API v1");
            options.DocumentTitle = "AppCore API — Tài liệu API";
            options.DisplayRequestDuration();
        });

        return app;
    }

    public static IServiceCollection AddCustomSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(setup =>
        {
            setup.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "AppCore API",
                Version = "v1",
                Contact = new OpenApiContact { Name = "AppCore Team" },
                Description = """
                    ## AppCore API

                    Backend core framework (.NET 9) theo kiến trúc Clean Architecture, hỗ trợ đa tenant.

                    ### Xác thực
                    1. Lấy access token từ Identity Provider (JWT/OIDC).
                    2. Nhấn nút **Authorize**, dán `Bearer {token}` cho scheme **Bearer**.
                    3. Nhập mã tenant vào header **X-Tenant-ID** khi gọi các API thuộc tenant.

                    ### Định dạng response
                    Mọi API đều trả về envelope thống nhất:
                    - `success`: `true` khi thành công, `false` khi có lỗi.
                    - `data`: dữ liệu trả về khi thành công.
                    - `errors`: danh sách lỗi gồm `errorCode`, `fieldName`, `description`.
                    - API dạng danh sách có thêm: `pageNumber`, `pageSize`, `totalItems`, `totalPages`.

                    ### Mã trạng thái thường gặp
                    | Mã | Ý nghĩa |
                    |----|---------|
                    | 200 | Thành công |
                    | 400 | Dữ liệu không hợp lệ (validation) |
                    | 401 | Chưa xác thực hoặc token không hợp lệ |
                    | 403 | Không đủ quyền truy cập |
                    | 404 | Không tìm thấy tài nguyên |
                    | 500 | Lỗi hệ thống |

                    ### Phân quyền
                    - **Tenant Admin** — quản trị trong phạm vi tenant: người dùng, vai trò, phòng ban, sub-tenant, kênh, kết nối.
                    """
            });

            setup.CustomSchemaIds(x => x.FullName);

            var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xmlPath))
                setup.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);

            setup.OperationFilter<EndpointDescriptionOperationFilter>();
            setup.DocumentFilter<TagDescriptionDocumentFilter>();

            setup.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });

            setup.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    new string[] {}
                }
            });

            setup.AddSecurityDefinition("X-Tenant-ID", new OpenApiSecurityScheme
            {
                Description = "Tenant identifier header",
                Name = "X-Tenant-ID",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey
            });

            setup.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "X-Tenant-ID"
                        }
                    },
                    new string[] {}
                }
            });
        });

        return services;
    }
}
