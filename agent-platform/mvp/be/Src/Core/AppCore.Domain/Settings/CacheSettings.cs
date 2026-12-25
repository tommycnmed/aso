namespace AppCore.Domain.Settings;

public class CacheSettings
{
    public string CacheType { get; set; } = "Memory";
    public string? RedisConnectionString { get; set; }
    public int? DefaultExpirationMinutes { get; set; }
}
