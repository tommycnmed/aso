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

namespace AppCore.Infrastructure.Resources.Services;

public sealed class RabbitQueuePublisher : IQueuePublisher, IAsyncDisposable
{
    private readonly RabbitMQSettings _settings;
    private readonly ILogger<RabbitQueuePublisher> _logger;
    private readonly ConnectionFactory _factory;
    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitQueuePublisher(IOptions<QueueSettings> options, ILogger<RabbitQueuePublisher> logger)
    {
        _settings = options.Value.RabbitMQ;
        _logger = logger;
        _factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost
        };
    }

    public async Task PublishAsync<T>(string destination, T payload, string? correlationId = null, CancellationToken cancellationToken = default)
        where T : class
    {
        _connection ??= await _factory.CreateConnectionAsync(cancellationToken);
        _channel ??= await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(destination, durable: true, exclusive: false, autoDelete: false, arguments: null, cancellationToken: cancellationToken);

        var message = new QueueMessage<T>(Guid.NewGuid(), typeof(T).FullName ?? typeof(T).Name, payload, correlationId);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        await _channel.BasicPublishAsync(string.Empty, destination, mandatory: false, new BasicProperties { Persistent = true, ContentType = "application/json" }, body, cancellationToken);
        _logger.LogDebug("Published message {MessageId} to queue {Destination}", message.MessageId, destination);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
