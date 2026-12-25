using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Identity.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Identity;

public static class ServiceRegistration
{
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration, bool useInMemoryDatabase)
    {
        JsonWebTokenHandler.DefaultInboundClaimTypeMap.Clear();

        var jwtSettings = configuration.GetSection("JwtSettings").Get<JwtSettings>() ?? new JwtSettings();
        services.AddSingleton(jwtSettings);

        var keycloakAdminSettings = configuration.GetSection("KeycloakAdmin").Get<KeycloakAdminSettings>() ?? new KeycloakAdminSettings();
        services.AddSingleton(keycloakAdminSettings);
        services.AddSingleton<IIdentityAdminService, KeycloakAdminService>();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = jwtSettings.RequireHttpsMetadata;
            options.SaveToken = true;

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                ValidateIssuer = jwtSettings.RequireHttpsMetadata,
                ValidateAudience = jwtSettings.RequireHttpsMetadata,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(5),
                RoleClaimType = "roles",
                ValidIssuer = jwtSettings.Authority,
                ValidAudience = jwtSettings.Audience,

                IssuerSigningKeyResolver = (token, securityToken, kid, validationParameters) =>
                {
                    var configManager = new Microsoft.IdentityModel.Protocols.ConfigurationManager<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration>(
                        $"{jwtSettings.Authority}/.well-known/openid-configuration",
                        new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfigurationRetriever(),
                        new Microsoft.IdentityModel.Protocols.HttpDocumentRetriever { RequireHttps = jwtSettings.RequireHttpsMetadata });

                    var config = configManager.GetConfigurationAsync().Result;
                    return config.SigningKeys;
                }
            };

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    return Task.CompletedTask;
                },
                OnTokenValidated = context =>
                {
                    var principal = context.Principal;
                    if (principal?.Identity?.IsAuthenticated == true)
                    {
                        var realmAccess = principal.FindFirst("realm_access")?.Value;
                        if (!string.IsNullOrWhiteSpace(realmAccess))
                        {
                            try
                            {
                                using var doc = System.Text.Json.JsonDocument.Parse(realmAccess);
                                if (doc.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == System.Text.Json.JsonValueKind.Array)
                                {
                                    var identity = principal.Identity as System.Security.Claims.ClaimsIdentity;
                                    foreach (var role in roles.EnumerateArray())
                                    {
                                        var value = role.GetString();
                                        if (!string.IsNullOrWhiteSpace(value))
                                        {
                                            identity?.AddClaim(new System.Security.Claims.Claim("roles", value));
                                        }
                                    }
                                }
                            }
                            catch (System.Text.Json.JsonException)
                            {
                            }
                        }
                    }
                    return Task.CompletedTask;
                }
            };
        });

        return services;
    }
}

public class JwtSettings
{
    public string Authority { get; set; } = "https://localhost:5001";
    public string Audience { get; set; } = "appcore-api";
    public bool RequireHttpsMetadata { get; set; } = false;
}
