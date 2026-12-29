namespace AppCore.Infrastructure.Search.Settings;

public sealed class ElasticsearchSettings
{
    public bool Enabled { get; set; }
    public string[] Nodes { get; set; } = ["http://localhost:9200"];
    public string? Username { get; set; }
    public string? Password { get; set; }
    public int RequestTimeoutSeconds { get; set; } = 30;
    public int MaxRetries { get; set; } = 2;
}
