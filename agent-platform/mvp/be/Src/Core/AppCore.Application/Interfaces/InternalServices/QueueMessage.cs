using System;
using System.Collections.Generic;

namespace AppCore.Application.Interfaces.InternalServices;

public sealed record QueueMessage<T>(
    Guid MessageId,
    string MessageType,
    T Payload,
    string? CorrelationId = null,
    IReadOnlyDictionary<string, string>? Headers = null)
    where T : class;
