namespace AppCore.Infrastructure.Resources.Settings;

public class MinioSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool UseSSL { get; set; } = false;
    public string Region { get; set; } = "us-east-1";
    public int TimeoutMilliseconds { get; set; } = 300000;
}
