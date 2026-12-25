using System.Collections.Generic;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IDataConnectorRegistry
{
    IReadOnlyList<IDataConnector> Connectors { get; }

    IDataConnector? Resolve(string connectorType);

    IConnectorAuthProvider? ResolveAuth(string connectorType);
}
