using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Infrastructure.Resources.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AppCore.Infrastructure.Resources.Services;

public sealed class RabbitQueueConsumer : IQueueConsumer, IAsyncDisposable
{
    private readonly RabbitMQSettings _settings;
    private readonly ILogger<RabbitQueueConsumer> _logger;
    private IConnection? _connection;
    private IChannel? _channel;
    private string? _consumerTag;

    public RabbitQueueConsumer(IOptions<QueueSettings> options, ILogger<RabbitQueueConsumer> logger)
    {
        _settings = options.Value.RabbitMQ;
        _logger = logger;
    }

    public async Task ConsumeAsync<T>(QueueConsumerOptions<T> options, CancellationToken cancellationToken) where T : class
    {
        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(options.Destination, true, false, false, null, cancellationToken: cancellationToken);
        await _channel.BasicQosAsync(0, 1, false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            try
            {
                var message = JsonSerializer.Deserialize<QueueMessage<T>>(Encoding.UTF8.GetString(args.Body.Span))
                    ?? throw new InvalidOperationException("Queue message payload is invalid.");
                await options.Handler(message, cancellationToken);
                await _channel.BasicAckAsync(args.DeliveryTag, false, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process RabbitMQ message from {Destination}", options.Destination);
                await _channel.BasicNackAsync(args.DeliveryTag, false, requeue: true, cancellationToken);
            }
        };

        _consumerTag = await _channel.BasicConsumeAsync(options.Destination, autoAck: false, consumer, cancellationToken);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null && _consumerTag is not null)
            await _channel.BasicCancelAsync(_consumerTag);
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
