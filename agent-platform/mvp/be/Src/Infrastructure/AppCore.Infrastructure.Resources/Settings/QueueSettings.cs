namespace AppCore.Infrastructure.Resources.Settings;

public sealed class QueueSettings
{
    public string Provider { get; set; } = "RabbitMQ";
    public RabbitMQSettings RabbitMQ { get; set; } = new();
    public KafkaSettings Kafka { get; set; } = new();
}

public sealed class KafkaSettings
{
    public string BootstrapServers { get; set; } = "localhost:9092";
    public string ConsumerGroup { get; set; } = "appcore";
    public string ClientId { get; set; } = "appcore";
    public string SecurityProtocol { get; set; } = "Plaintext";
    public string? SaslMechanism { get; set; }
    public string? SaslUsername { get; set; }
    public string? SaslPassword { get; set; }
}
