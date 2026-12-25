namespace AppCore.Infrastructure.Ai.Settings;

public class AiSettings
{
    public const string SectionName = "AiSettings";

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gpt-4o-mini";

    public int TimeoutSeconds { get; set; } = 60;
}
