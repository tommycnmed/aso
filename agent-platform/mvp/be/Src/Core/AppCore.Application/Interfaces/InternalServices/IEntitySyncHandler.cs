using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IEntitySyncHandler
{
    string EntityName { get; }
    Task SyncAsync(EntityChangedMessage message, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}