using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public sealed record QueueConsumerOptions<T>(
    string Destination,
    string ConsumerGroup,
    Func<QueueMessage<T>, CancellationToken, Task> Handler)
    where T : class;
