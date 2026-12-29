using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Resources.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using System;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public class RabbitMQPublisher : IRabbitMQPublisher
{
    private readonly RabbitMQSettings _settings;
    private readonly ILogger<RabbitMQPublisher> _logger;
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;

    public RabbitMQPublisher(IOptions<RabbitMQSettings> settings, ILogger<RabbitMQPublisher> logger)
    {
        _settings = settings.Value;
        _logger = logger;
        InitializeConnectionAsync().GetAwaiter().GetResult();
    }

    private async Task InitializeConnectionAsync()
    {
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = _settings.HostName,
                Port = _settings.Port,
                UserName = _settings.UserName,
                Password = _settings.Password,
                VirtualHost = _settings.VirtualHost
            };

            _connection = await factory.CreateConnectionAsync();
            _channel = await _connection.CreateChannelAsync();

            _logger.LogInformation("RabbitMQ connection established successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to establish RabbitMQ connection");
            throw;
        }
    }

    public void PublishToQueue<T>(string queueName, T message) where T : class
    {
        PublishToQueueAsync(queueName, message).GetAwaiter().GetResult();
    }

    private async Task PublishToQueueAsync<T>(string queueName, T message) where T : class
    {
        try
        {
            if (_channel == null)
            {
                await InitializeConnectionAsync();
            }

            await DeclareQueueAsync(queueName);

            var jsonMessage = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(jsonMessage);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json"
            };

            await _channel!.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: queueName,
                mandatory: false,
                basicProperties: properties,
                body: body
            );

            _logger.LogInformation("Message published to queue {QueueName}: {Message}", queueName, jsonMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish message to queue {QueueName}", queueName);
            throw;
        }
    }

    public void PublishToExchange<T>(string exchangeName, string routingKey, T message) where T : class
    {
        PublishToExchangeAsync(exchangeName, routingKey, message).GetAwaiter().GetResult();
    }

    private async Task PublishToExchangeAsync<T>(string exchangeName, string routingKey, T message) where T : class
    {
        try
        {
            if (_channel == null)
            {
                await InitializeConnectionAsync();
            }

            var jsonMessage = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(jsonMessage);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json"
            };

            await _channel!.BasicPublishAsync(
                exchange: exchangeName,
                routingKey: routingKey,
                mandatory: false,
                basicProperties: properties,
                body: body
            );

            _logger.LogInformation("Message published to exchange {ExchangeName} with routing key {RoutingKey}: {Message}",
                exchangeName, routingKey, jsonMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish message to exchange {ExchangeName}", exchangeName);
            throw;
        }
    }

    public void DeclareQueue(string queueName, bool durable = true, bool exclusive = false, bool autoDelete = false)
    {
        DeclareQueueAsync(queueName, durable, exclusive, autoDelete).GetAwaiter().GetResult();
    }

    private async Task DeclareQueueAsync(string queueName, bool durable = true, bool exclusive = false, bool autoDelete = false)
    {
        try
        {
            if (_channel == null)
            {
                await InitializeConnectionAsync();
            }

            await _channel!.QueueDeclareAsync(
                queue: queueName,
                durable: durable,
                exclusive: exclusive,
                autoDelete: autoDelete,
                arguments: null
            );

            _logger.LogInformation("Queue {QueueName} declared", queueName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to declare queue {QueueName}", queueName);
            throw;
        }
    }

    public void DeclareExchange(string exchangeName, string exchangeType = "direct", bool durable = true, bool autoDelete = false)
    {
        DeclareExchangeAsync(exchangeName, exchangeType, durable, autoDelete).GetAwaiter().GetResult();
    }

    private async Task DeclareExchangeAsync(string exchangeName, string exchangeType = "direct", bool durable = true, bool autoDelete = false)
    {
        try
        {
            if (_channel == null)
            {
                await InitializeConnectionAsync();
            }

            await _channel!.ExchangeDeclareAsync(
                exchange: exchangeName,
                type: exchangeType,
                durable: durable,
                autoDelete: autoDelete,
                arguments: null
            );

            _logger.LogInformation("Exchange {ExchangeName} of type {ExchangeType} declared", exchangeName, exchangeType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to declare exchange {ExchangeName}", exchangeName);
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            _channel?.CloseAsync().GetAwaiter().GetResult();
            _channel?.Dispose();
            _connection?.CloseAsync().GetAwaiter().GetResult();
            _connection?.Dispose();

            _logger.LogInformation("RabbitMQ connection closed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disposing RabbitMQ connection");
        }
        finally
        {
            _disposed = true;
        }
    }
}
