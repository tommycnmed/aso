using AppCore.Application.Interfaces.InternalServices;

namespace AppCore.Infrastructure.Resources.Settings;

public sealed class ConnectorOAuthSettings : IConnectorAuthFlowOptions
{
    public string PublicApiUrl { get; set; } = "http://localhost:8080";

    public string TenantConsoleUrl { get; set; } = "http://localhost:5200";

    public int StateLifetimeMinutes { get; set; } = 15;
}
