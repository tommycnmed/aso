namespace AppCore.Domain.Settings;

public sealed class TikTokSettings
{
    public string AppKey { get; set; } = string.Empty;

    public string AppSecret { get; set; } = string.Empty;

    public string AccessToken { get; set; } = string.Empty;

    public string RefreshToken { get; set; } = string.Empty;

    public string ShopCipher { get; set; } = string.Empty;

    public string ApiBaseUrl { get; set; } = "https://open-api.tiktokglobalshop.com";

    public string AuthBaseUrl { get; set; } = "https://auth.tiktok-shops.com";

    public int PageSize { get; set; } = 80;

    public int RequestTimeoutSeconds { get; set; } = 30;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppKey)
        && !string.IsNullOrWhiteSpace(AppSecret)
        && (!string.IsNullOrWhiteSpace(AccessToken) || !string.IsNullOrWhiteSpace(RefreshToken));
}

public sealed class LarkSettings
{
    public string AppId { get; set; } = string.Empty;

    public string AppSecret { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://open.larksuite.com/open-apis";

    public string AuthBaseUrl { get; set; } = "https://accounts.larksuite.com";

    public string Scopes { get; set; } = string.Empty;

    public string FolderToken { get; set; } = string.Empty;

    public bool IncludeSheets { get; set; } = true;

    public int PageSize { get; set; } = 500;

    public int MaxFolderDepth { get; set; } = 5;

    public int RequestTimeoutSeconds { get; set; } = 30;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppId)
        && !string.IsNullOrWhiteSpace(AppSecret);
}
