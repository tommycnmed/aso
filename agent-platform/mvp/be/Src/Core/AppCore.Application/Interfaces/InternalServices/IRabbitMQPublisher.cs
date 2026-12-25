using System;

namespace AppCore.Application.Interfaces;

public interface IRabbitMQPublisher : IDisposable
{
    void PublishToQueue<T>(string queueName, T message) where T : class;

    void PublishToExchange<T>(string exchangeName, string routingKey, T message) where T : class;

    void DeclareQueue(string queueName, bool durable = true, bool exclusive = false, bool autoDelete = false);

    void DeclareExchange(string exchangeName, string exchangeType = "direct", bool durable = true, bool autoDelete = false);
}
