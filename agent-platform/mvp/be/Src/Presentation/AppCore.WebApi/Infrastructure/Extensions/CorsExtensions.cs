using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppCore.WebApi.Infrastructure.Extensions;

public static class CorsExtensions
{
    public static IServiceCollection AddConfiguredCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        return services.AddCors(x =>
        {
            x.AddPolicy("Frontend", b =>
            {
                if (origins.Length > 0)
                {
                    b.WithOrigins(origins);
                }

                b.AllowAnyHeader().AllowAnyMethod();
            });
        });
    }
    public static IApplicationBuilder UseConfiguredCors(this IApplicationBuilder app)
    {
        return app.UseCors("Frontend");
    }
}
