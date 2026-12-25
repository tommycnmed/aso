using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Ai.Services;
using AppCore.Infrastructure.Ai.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppCore.Infrastructure.Ai;

public static class ServiceRegistration
{
    public static IServiceCollection AddAiInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AiSettings.SectionName);
        var settings = new AiSettings
        {
            BaseUrl = section["BaseUrl"] ?? string.Empty,
            ApiKey = section["ApiKey"] ?? string.Empty,
            Model = string.IsNullOrWhiteSpace(section["Model"]) ? "gpt-4o-mini" : section["Model"]!,
            TimeoutSeconds = int.TryParse(section["TimeoutSeconds"], out var timeout) && timeout > 0 ? timeout : 60,
        };

        services.AddSingleton(settings);
        services.AddDataProtection();
        services.AddSingleton<IAiCredentialProtector, DataProtectionCredentialProtector>();
        services.AddSingleton<IAiChatCompletionService, AiChatCompletionService>();
        return services;
    }
}
