using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Resources.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public class RabbitMQConsumer : IRabbitMQConsumer
{
    private readonly RabbitMQSettings _settings;
    private readonly ILogger<RabbitMQConsumer> _logger;
    private IConnection? _connection;
    private IChannel? _channel;
    private string? _consumerTag;
    private bool _disposed;

    public RabbitMQConsumer(IOptions<RabbitMQSettings> settings, ILogger<RabbitMQConsumer> logger)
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

            _logger.LogInformation("RabbitMQ consumer connection established successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to establish RabbitMQ consumer connection");
            throw;
        }
    }

    public void StartConsuming<T>(string queueName, Action<T> onMessageReceived, bool autoAck = false) where T : class
    {
        StartConsumingAsync<T>(queueName, msg =>
        {
            onMessageReceived(msg);
            return Task.CompletedTask;
        }, autoAck);
    }

    public void StartConsumingAsync<T>(string queueName, Func<T, Task> onMessageReceivedAsync, bool autoAck = false) where T : class
    {
        StartConsumingInternalAsync(queueName, onMessageReceivedAsync, autoAck).GetAwaiter().GetResult();
    }

    private async Task StartConsumingInternalAsync<T>(string queueName, Func<T, Task> onMessageReceivedAsync, bool autoAck = false) where T : class
    {
        try
        {
            if (_channel == null)
            {
                await InitializeConnectionAsync();
            }

            await _channel!.QueueDeclareAsync(
                queue: queueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null
            );

            await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            
            consumer.ReceivedAsync += async (model, ea) =>
            {
                try
                {
                    var body = ea.Body.ToArray();
                    var message = Encoding.UTF8.GetString(body);
                    var deserializedMessage = JsonSerializer.Deserialize<T>(message);

                    if (deserializedMessage != null)
                    {
                        _logger.LogInformation("Message received from queue {QueueName}: {Message}", queueName, message);
                        await onMessageReceivedAsync(deserializedMessage);

                        if (!autoAck)
                        {
                            await _channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing message from queue {QueueName}", queueName);
                    
                    if (!autoAck)
                    {
                        await _channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true);
                    }
                }
            };

            _consumerTag = await _channel.BasicConsumeAsync(
                queue: queueName,
                autoAck: autoAck,
                consumer: consumer
            );

            _logger.LogInformation("Started consuming messages from queue {QueueName}", queueName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start consuming from queue {QueueName}", queueName);
            throw;
        }
    }

    public void StopConsuming()
    {
        StopConsumingAsync().GetAwaiter().GetResult();
    }

    private async Task StopConsumingAsync()
    {
        try
        {
            if (_channel != null && _consumerTag != null)
            {
                await _channel.BasicCancelAsync(_consumerTag);
                _logger.LogInformation("Stopped consuming messages");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping consumer");
            throw;
        }
    }

    public void Acknowledge(ulong deliveryTag)
    {
        AcknowledgeAsync(deliveryTag).GetAwaiter().GetResult();
    }

    private async Task AcknowledgeAsync(ulong deliveryTag)
    {
        try
        {
            if (_channel != null)
            {
                await _channel.BasicAckAsync(deliveryTag: deliveryTag, multiple: false);
                _logger.LogDebug("Message acknowledged: {DeliveryTag}", deliveryTag);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error acknowledging message {DeliveryTag}", deliveryTag);
            throw;
        }
    }

    public void Reject(ulong deliveryTag, bool requeue = false)
    {
        RejectAsync(deliveryTag, requeue).GetAwaiter().GetResult();
    }

    private async Task RejectAsync(ulong deliveryTag, bool requeue = false)
    {
        try
        {
            if (_channel != null)
            {
                await _channel.BasicRejectAsync(deliveryTag: deliveryTag, requeue: requeue);
                _logger.LogDebug("Message rejected: {DeliveryTag}, Requeue: {Requeue}", deliveryTag, requeue);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting message {DeliveryTag}", deliveryTag);
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            StopConsuming();
            _channel?.CloseAsync().GetAwaiter().GetResult();
            _channel?.Dispose();
            _connection?.CloseAsync().GetAwaiter().GetResult();
            _connection?.Dispose();

            _logger.LogInformation("RabbitMQ consumer connection closed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disposing RabbitMQ consumer connection");
        }
        finally
        {
            _disposed = true;
        }
    }
}