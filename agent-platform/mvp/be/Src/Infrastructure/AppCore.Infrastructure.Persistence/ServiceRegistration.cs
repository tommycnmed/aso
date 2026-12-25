using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Domain.Settings;
using AppCore.Infrastructure.Persistence.Contexts;
using AppCore.Infrastructure.Persistence.Repositories;
using AppCore.Infrastructure.Persistence.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using Microsoft.EntityFrameworkCore;

namespace AppCore.Infrastructure.Persistence;

public static class ServiceRegistration
{
    public static IServiceCollection AddPersistenceInfrastructure(this IServiceCollection services, IConfiguration configuration, bool useInMemoryDatabase)
    {
        var cacheSettings = new CacheSettings();
        configuration.GetSection("CacheSettings").Bind(cacheSettings);
        services.AddSingleton(cacheSettings);

        if (cacheSettings.CacheType.Equals("Redis", StringComparison.OrdinalIgnoreCase))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = cacheSettings.RedisConnectionString;
            });

            services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(sp =>
                StackExchange.Redis.ConnectionMultiplexer.Connect(cacheSettings.RedisConnectionString));

            services.AddSingleton<ICacheService, RedisCacheService>();
        }
        else
        {
            services.AddMemoryCache();
            services.AddSingleton<ICacheService, MemoryCacheService>();
        }

        if (useInMemoryDatabase)
        {
            services.AddDbContext<MasterDbContext>(options => options.UseInMemoryDatabase(nameof(MasterDbContext)));
            services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(nameof(ApplicationDbContext)));
        }
        else
        {
            services.AddDbContext<MasterDbContext>(opt =>
            {
                opt.UseNpgsql(configuration.GetConnectionString("MasterConnection"), npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "AppCore_Master");
                })
                .UseSnakeCaseNamingConvention();
            });

            services.AddDbContext<ApplicationDbContext>(opt =>
            {
                opt.UseNpgsql(
                    configuration.GetConnectionString("ApplicationConnection")
                    ?? configuration.GetConnectionString("MasterConnection"),
                    npgsqlOptions => npgsqlOptions.MigrationsHistoryTable(
                        "__EFMigrationsHistory", "public"))
                    .UseSnakeCaseNamingConvention();
            });
        }

        services.AddScoped<IMasterUnitOfWork, MasterUnitOfWork>();
        services.AddScoped<IApplicationUnitOfWork, ApplicationUnitOfWork>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddSingleton<IIntegrationSettingsProvider, IntegrationSettingsProvider>();
        services.AddScoped<ITenantResolver, TenantResolver>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IModelQueryExecutor, ModelQueryExecutor>();
        services.AddScoped<IModelMaterializer, ModelMaterializer>();

        return services;
    }
}
