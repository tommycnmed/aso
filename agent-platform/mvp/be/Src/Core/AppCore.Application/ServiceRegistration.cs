using FluentValidation;
using AppCore.Application.Features.DashboardStudio.AiCommentary;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Features.Users;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Reflection;

namespace AppCore.Application;

public static class ServiceRegistration
{
    public static IServiceCollection AddApplicationLayer(this IServiceCollection services, IHostEnvironment? environment = null)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        services.AddScoped<IUserProvisioningService, UserProvisioningService>();
        services.AddScoped<IModelQueryService, ModelQueryService>();
        services.AddScoped<IAiCommentaryWorker, AiCommentaryWorker>();

        return services;
    }

    public static IServiceCollection AddEntitySyncHandler<THandler>(this IServiceCollection services)
        where THandler : class, IEntitySyncHandler
    {
        services.AddScoped<IEntitySyncHandler, THandler>();
        return services;
    }
}