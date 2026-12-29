using AppCore.Application;
using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Ai;
using AppCore.Infrastructure.Identity;
using AppCore.Infrastructure.Persistence;
using AppCore.Infrastructure.Resources;
using AppCore.Infrastructure.Search;
using AppCore.WebApi.Infrastructure.Extensions;
using AppCore.WebApi.Infrastructure.Middlewares;
using AppCore.WebApi.Infrastructure.Converters;
using AppCore.WebApi.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using System;

var builder = WebApplication.CreateBuilder(args);

Npgsql.NpgsqlConnection.GlobalTypeMapper.EnableDynamicJson();

bool useInMemoryDatabase = builder.Configuration.GetValue<bool>("UseInMemoryDatabase");

builder.Services.AddApplicationLayer(builder.Environment);
builder.Services.AddPersistenceInfrastructure(builder.Configuration, useInMemoryDatabase);
builder.Services.AddIdentityInfrastructure(builder.Configuration, useInMemoryDatabase);
builder.Services.AddResourcesInfrastructure(builder.Configuration);
builder.Services.AddSearchInfrastructure(builder.Configuration);
builder.Services.AddAiInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthenticatedUserService, AuthenticatedUserService>();
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddHostedService<DataSyncSchedulerService>();
builder.Services.AddHostedService<ModelRefreshSchedulerService>();
builder.Services.AddHostedService<WidgetCommentarySchedulerService>();
builder.Services.AddHostedService<DynamicDashboardSeedService>();
builder.Services.AddMediator();
builder.Services.AddEndpointsApiExplorer();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new StringNullableEnumConverterFactory());
});

builder.Services.Configure<JsonOptions>(options =>
{
    options.JsonSerializerOptions.Converters.Add(new StringNullableEnumConverterFactory());
});

builder.Services.AddCustomSwagger();
builder.Services.AddConfiguredCors(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();
builder.Host.UseSerilog((context, configuration) => configuration.ReadFrom.Configuration(context.Configuration));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    try
    {
    }
    catch (Exception ex)
    {
        Log.Error(ex, "An error occurred while seeding the database.");
    }
}

app.UseConfiguredCors();
app.UseRouting();
app.UseMiddleware<TenantContextMiddleware>();
app.UseAuthentication();
app.UseMiddleware<TenantSubscriptionMiddleware>();
app.UseAuthorization();
app.UseCustomSwagger();
app.UseMiddleware<ErrorHandlerMiddleware>();
app.UseHealthChecks("/health");
app.UseSerilogRequestLogging();
app.MapEndpoints();
app.Run();

public partial class Program
{
}
