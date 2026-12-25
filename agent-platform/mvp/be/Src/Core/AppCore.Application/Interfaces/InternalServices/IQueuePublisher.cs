using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IQueuePublisher
{
    Task PublishAsync<T>(
        string destination,
        T payload,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
        where T : class;
}
