using System;
using System.Threading.Tasks;


namespace AppCore.Application.Interfaces;

public interface IRabbitMQConsumer : IDisposable
{
    void StartConsuming<T>(string queueName, Action<T> onMessageReceived, bool autoAck = false) where T : class;

    void StartConsumingAsync<T>(string queueName, Func<T, Task> onMessageReceivedAsync, bool autoAck = false) where T : class;

    void StopConsuming();

    void Acknowledge(ulong deliveryTag);

    void Reject(ulong deliveryTag, bool requeue = false);
}
