using AppCore.Application.Interfaces.InternalServices;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Infrastructure.Resources.Services.Connectors;

public sealed class ConnectorRegistry : IDataConnectorRegistry
{
    private readonly IReadOnlyList<IConnectorAuthProvider> _authProviders;

    public ConnectorRegistry(IEnumerable<IDataConnector> connectors, IEnumerable<IConnectorAuthProvider> authProviders)
    {
        Connectors = connectors.ToList();
        _authProviders = authProviders.ToList();
    }

    public IReadOnlyList<IDataConnector> Connectors { get; }

    public IDataConnector? Resolve(string connectorType)
    {
        if (string.IsNullOrWhiteSpace(connectorType))
            return null;

        var matches = Connectors.Where(c => Matches(c.ConnectorType, connectorType)).ToList();
        if (matches.Count == 0)
            return null;

        return matches.FirstOrDefault(c => !c.IsSimulated && c.IsConfigured)
               ?? matches.FirstOrDefault(c => c.IsSimulated)
               ?? matches.FirstOrDefault(c => !c.IsSimulated)
               ?? matches[0];
    }

    public IConnectorAuthProvider? ResolveAuth(string connectorType)
    {
        if (string.IsNullOrWhiteSpace(connectorType))
            return null;

        return _authProviders.FirstOrDefault(p => Matches(p.ConnectorType, connectorType));
    }

    private static bool Matches(string prefix, string connectorType)
        => connectorType.Equals(prefix, StringComparison.OrdinalIgnoreCase)
           || connectorType.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase);
}
