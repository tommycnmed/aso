using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public record ConnectorAuthUrlResult(bool Configured, string? Url, string? Message);

public record ConnectorAuthExchangeResult(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset? ExpiresAt,
    string? AccountName,
    string? Error = null)
{
    public bool Success => string.IsNullOrWhiteSpace(Error) && !string.IsNullOrWhiteSpace(AccessToken);

    public static ConnectorAuthExchangeResult Fail(string error) => new(string.Empty, null, null, null, error);
}

public interface IConnectorAuthProvider
{
    string ConnectorType { get; }

    bool IsConfigured { get; }

    ConnectorAuthUrlResult BuildAuthUrl(string state, string redirectUri);

    Task<ConnectorAuthExchangeResult> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default);
}

public interface IConnectorAuthFlowOptions
{
    string PublicApiUrl { get; }

    string TenantConsoleUrl { get; }

    int StateLifetimeMinutes { get; }
}
