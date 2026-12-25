using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IQueueConsumer
{
    Task ConsumeAsync<T>(QueueConsumerOptions<T> options, CancellationToken cancellationToken)
        where T : class;
}
