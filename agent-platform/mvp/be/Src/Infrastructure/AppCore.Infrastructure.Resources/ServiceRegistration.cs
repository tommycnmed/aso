using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Settings;
using AppCore.Infrastructure.Resources.Services;
using AppCore.Infrastructure.Resources.Services.Connectors;
using AppCore.Infrastructure.Resources.Services.Connectors.Lark;
using AppCore.Infrastructure.Resources.Services.Connectors.TikTokShop;
using AppCore.Infrastructure.Resources.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;

namespace AppCore.Infrastructure.Resources;

public static class ServiceRegistration
{
    public static IServiceCollection AddResourcesInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ITranslator, Translator>();

        services.Configure<MinioSettings>(configuration.GetSection("MinioSettings"));
        
        services.AddSingleton<IFileService, MinIOService>();

        services.AddOptions<QueueSettings>()
            .Bind(configuration.GetSection("QueueSettings"))
            .Validate(settings => settings.Provider.Equals("RabbitMQ", StringComparison.OrdinalIgnoreCase)
                || settings.Provider.Equals("Kafka", StringComparison.OrdinalIgnoreCase),
                "QueueSettings:Provider must be RabbitMQ or Kafka")
            .ValidateOnStart();

        var provider = configuration["QueueSettings:Provider"] ?? "RabbitMQ";
        if (provider.Equals("Kafka", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IQueuePublisher, KafkaQueuePublisher>();
            services.AddSingleton<IQueueConsumer, KafkaQueueConsumer>();
        }
        else
        {
            services.AddSingleton<IQueuePublisher, RabbitQueuePublisher>();
            services.AddSingleton<IQueueConsumer, RabbitQueueConsumer>();
        }

        services.AddHostedService<EntitySyncConsumerService>();
        services.AddHostedService<DatasetSyncedRefreshConsumer>();
        services.AddHostedService<FormSubmittedRefreshConsumer>();

        services.Configure<TikTokSettings>(configuration.GetSection("Integrations:TikTok"));
        services.Configure<LarkSettings>(configuration.GetSection("Integrations:Lark"));
        services.Configure<ConnectorOAuthSettings>(configuration.GetSection("Integrations:OAuth"));
        services.AddSingleton<IConnectorAuthFlowOptions>(sp =>
            sp.GetRequiredService<IOptions<ConnectorOAuthSettings>>().Value);
        services.AddSingleton<TikTokShopApiClient>();
        services.AddSingleton<LarkApiClient>();
        services.AddSingleton<IDataConnector, SimulatedTikTokConnector>();
        services.AddSingleton<IDataConnector, SimulatedLarkConnector>();
        services.AddSingleton<IDataConnector, TikTokShopConnector>();
        services.AddSingleton<IDataConnector, LarkConnector>();
        services.AddSingleton<IConnectorAuthProvider, TikTokAuthProvider>();
        services.AddSingleton<IConnectorAuthProvider, LarkAuthProvider>();
        services.AddSingleton<IDataConnectorRegistry, ConnectorRegistry>();
        services.AddScoped<ISyncRunner, SyncRunner>();
        services.AddSingleton<IConnectorRequestLogger, ConnectorRequestLogger>();

        services.AddTransient<IExportService, ExportService>();
        
        services.AddTransient<IImportService, ImportService>();

        return services;
    }
}
