using System;
using AppCore.Application.Interfaces.Services;
using AppCore.Application.Interfaces.Repositories;
using AppCore.Infrastructure.Search.Clients;
using AppCore.Infrastructure.Search.Repositories;
using AppCore.Infrastructure.Search.Services;
using AppCore.Infrastructure.Search.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppCore.Infrastructure.Search;

public static class ServiceRegistration
{
    public static IServiceCollection AddSearchInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ElasticsearchSettings>()
            .Bind(configuration.GetSection("ElasticsearchSettings"))
            .Validate(settings => settings.Nodes.Length > 0, "ElasticsearchSettings:Nodes must contain at least one node.")
            .Validate(settings => settings.RequestTimeoutSeconds > 0, "ElasticsearchSettings:RequestTimeoutSeconds must be greater than zero.")
            .ValidateOnStart();

        services.AddSingleton<IElasticsearchClientFactory, ElasticsearchClientFactory>();
        services.AddSingleton(sp => sp.GetRequiredService<IElasticsearchClientFactory>().Create());
        services.AddScoped(typeof(ISearchRepository<>), typeof(ElasticsearchRepository<>));
        services.AddScoped(typeof(IConsistentSearchService<>), typeof(ConsistentSearchService<>));
        return services;
    }
}
