using System;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.Connections;

public enum LarkSourceKind
{
    Unknown,
    Folder,
    Base,
    Sheet,
    Wiki,
}

public sealed record LarkSourceRef(LarkSourceKind Kind, string Token)
{
    public static string? ValidationError(string? connectorType, string? sourceToken)
        => string.Equals(connectorType, "lark", StringComparison.OrdinalIgnoreCase)
           && !string.IsNullOrWhiteSpace(sourceToken)
           && !TryParse(sourceToken, out _, out var error)
            ? error
            : null;

    private static readonly Regex TokenPattern = new("^[A-Za-z0-9_-]{6,}$", RegexOptions.Compiled);

    public static bool TryParse(string? input, out LarkSourceRef? source, out string? error)
    {
        source = null;
        error = null;
        var text = input?.Trim() ?? "";
        if (text.Length == 0)
        {
            error = "Token nguồn dữ liệu đang trống.";
            return false;
        }

        if (!text.Contains('/'))
        {
            if (!TokenPattern.IsMatch(text))
            {
                error = $"Token nguồn '{text}' không hợp lệ — nhập ID (chỉ gồm chữ và số) hoặc dán URL Lark.";
                return false;
            }
            source = new LarkSourceRef(LarkSourceKind.Unknown, text);
            return true;
        }

        var withScheme = text.Contains("://", StringComparison.Ordinal) ? text : "https://" + text;
        if (!Uri.TryCreate(withScheme, UriKind.Absolute, out var uri))
        {
            error = "URL nguồn Lark không hợp lệ.";
            return false;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            var kind = segments[i].ToLowerInvariant() switch
            {
                "base" => LarkSourceKind.Base,
                "folder" => LarkSourceKind.Folder,
                "sheets" => LarkSourceKind.Sheet,
                "wiki" => LarkSourceKind.Wiki,
                _ => (LarkSourceKind?)null,
            };
            if (kind is null)
                continue;
            var token = segments[i + 1];
            if (kind == LarkSourceKind.Wiki && token.Equals("settings", StringComparison.OrdinalIgnoreCase))
                break;
            if (!TokenPattern.IsMatch(token))
                break;
            source = new LarkSourceRef(kind.Value, token);
            return true;
        }

        error = "URL Lark không chứa token nguồn — dùng link dạng /base/..., /wiki/..., /drive/folder/... hoặc /sheets/....";
        return false;
    }
}
