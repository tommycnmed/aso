using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Infrastructure.Resources.Settings;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace AppCore.Infrastructure.Resources.Services;

public sealed class KafkaQueueConsumer : IQueueConsumer, IDisposable
{
    private readonly KafkaSettings _settings;
    private IConsumer<Ignore, string>? _consumer;

    public KafkaQueueConsumer(IOptions<QueueSettings> options)
    {
        _settings = options.Value.Kafka;
    }

    public async Task ConsumeAsync<T>(QueueConsumerOptions<T> options, CancellationToken cancellationToken) where T : class
    {
        _consumer = new ConsumerBuilder<Ignore, string>(new ConsumerConfig
        {
            BootstrapServers = _settings.BootstrapServers,
            GroupId = string.IsNullOrWhiteSpace(options.ConsumerGroup) ? _settings.ConsumerGroup : options.ConsumerGroup,
            ClientId = _settings.ClientId,
            EnableAutoCommit = false,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            SecurityProtocol = Enum.Parse<SecurityProtocol>(_settings.SecurityProtocol, true)
        }).Build();
        _consumer.Subscribe(options.Destination);

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var result = _consumer.Consume(cancellationToken);
                var message = JsonSerializer.Deserialize<QueueMessage<T>>(result.Message.Value)
                    ?? throw new InvalidOperationException("Queue message payload is invalid.");
                await options.Handler(message, cancellationToken);
                _consumer.Commit(result);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public void Dispose() => _consumer?.Dispose();
}
