using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Infrastructure.Resources.Settings;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace AppCore.Infrastructure.Resources.Services;

public sealed class KafkaQueuePublisher : IQueuePublisher, IDisposable
{
    private readonly IProducer<Null, string> _producer;

    public KafkaQueuePublisher(IOptions<QueueSettings> options)
    {
        var settings = options.Value.Kafka;
        _producer = new ProducerBuilder<Null, string>(new ProducerConfig
        {
            BootstrapServers = settings.BootstrapServers,
            ClientId = settings.ClientId,
            SecurityProtocol = Enum.Parse<SecurityProtocol>(settings.SecurityProtocol, true)
        }).Build();
    }

    public async Task PublishAsync<T>(string destination, T payload, string? correlationId = null, CancellationToken cancellationToken = default) where T : class
    {
        var message = new QueueMessage<T>(Guid.NewGuid(), typeof(T).FullName ?? typeof(T).Name, payload, correlationId);
        await _producer.ProduceAsync(destination, new Message<Null, string> { Value = JsonSerializer.Serialize(message) }, cancellationToken);
    }

    public void Dispose() => _producer.Dispose();
}
