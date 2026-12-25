using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.Skills;

public sealed record SkillParameter(string Key, string Label, string Type, string? Default, bool Required);

public sealed record ParsedSkill(
    string Code,
    string Name,
    string Description,
    string SkillMd,
    IReadOnlyDictionary<string, string> Files,
    IReadOnlyList<SkillParameter> Parameters,
    string Checksum,
    IReadOnlyList<string> Warnings);

public sealed record SkillPackageResult(ParsedSkill? Skill, IReadOnlyList<string> Errors)
{
    public bool Success => Skill is not null && Errors.Count == 0;
}

public static partial class SkillPackage
{
    public const string SkillFile = "SKILL.md";
    public const string ParametersFile = "parameters.json";
    public const int MaxFiles = 60;
    public const int MaxFileBytes = 512 * 1024;
    public const int MaxTotalBytes = 2 * 1024 * 1024;
    public const int MaxZipBytes = 4 * 1024 * 1024;
    public const int MaxDescriptionLength = 1024;
    public const int MaxParameters = 30;

    public static readonly IReadOnlySet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".markdown", ".txt", ".json", ".yaml", ".yml", ".csv", ".tsv", ".html", ".xml", ".css",
        ".py", ".js", ".ts", ".sh", ".sql",
    };

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static SkillPackageResult FromZip(Stream zip)
    {
        var errors = new List<string>();
        var raw = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
            long total = 0;
            foreach (var entry in archive.Entries)
            {
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                    continue;
                if (raw.Count >= MaxFiles)
                {
                    errors.Add($"Gói có quá {MaxFiles} file.");
                    break;
                }
                if (entry.Length > MaxFileBytes)
                {
                    errors.Add($"File '{entry.FullName}' lớn hơn {MaxFileBytes / 1024} KB.");
                    continue;
                }

                using var stream = entry.Open();
                var buffer = new MemoryStream();
                var chunk = new byte[8192];
                int read;
                while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                {
                    buffer.Write(chunk, 0, read);
                    total += read;
                    if (buffer.Length > MaxFileBytes || total > MaxTotalBytes)
                    {
                        errors.Add(total > MaxTotalBytes
                            ? $"Gói giải nén lớn hơn {MaxTotalBytes / 1024 / 1024} MB."
                            : $"File '{entry.FullName}' lớn hơn {MaxFileBytes / 1024} KB.");
                        return new SkillPackageResult(null, errors);
                    }
                }

                try
                {
                    raw[entry.FullName.Replace('\\', '/')] = StrictUtf8.GetString(buffer.ToArray());
                }
                catch (DecoderFallbackException)
                {
                    errors.Add($"File '{entry.FullName}' không phải văn bản UTF-8.");
                }
            }
        }
        catch (InvalidDataException)
        {
            return new SkillPackageResult(null, ["Không đọc được file .zip (file hỏng hoặc không phải zip)."]);
        }

        if (errors.Count > 0)
            return new SkillPackageResult(null, errors);
        return FromFiles(StripCommonRoot(raw));
    }

    public static SkillPackageResult FromFiles(IReadOnlyDictionary<string, string> input)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (input.Count == 0)
            return new SkillPackageResult(null, ["Gói trống."]);
        if (input.Count > MaxFiles)
            return new SkillPackageResult(null, [$"Gói có quá {MaxFiles} file."]);

        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        long total = 0;
        foreach (var (path, content) in input)
        {
            if (!IsSafePath(path, out var normalized))
            {
                errors.Add($"Đường dẫn '{path}' không hợp lệ (không dùng '..', đường dẫn tuyệt đối hoặc ký tự lạ).");
                continue;
            }
            if (!TextExtensions.Contains(Path.GetExtension(normalized)))
            {
                errors.Add($"File '{normalized}': chỉ nhận file văn bản ({string.Join(", ", TextExtensions.Order())}).");
                continue;
            }
            if (content.Contains('\0'))
            {
                errors.Add($"File '{normalized}' chứa byte NUL, không phải văn bản.");
                continue;
            }
            var bytes = Encoding.UTF8.GetByteCount(content);
            total += bytes;
            if (bytes > MaxFileBytes)
                errors.Add($"File '{normalized}' lớn hơn {MaxFileBytes / 1024} KB.");
            if (!files.TryAdd(normalized, content))
                errors.Add($"File '{normalized}' bị trùng.");
        }
        if (total > MaxTotalBytes)
            errors.Add($"Tổng dung lượng lớn hơn {MaxTotalBytes / 1024 / 1024} MB.");

        if (!files.TryGetValue(SkillFile, out var skillMd))
        {
            errors.Add($"Thiếu {SkillFile} ở thư mục gốc của gói.");
            return new SkillPackageResult(null, errors);
        }

        var meta = ParseFrontmatter(skillMd);
        if (meta.Error is not null)
            errors.Add(meta.Error);

        foreach (var (path, content) in files)
            if (FindSecret(content) is { } secret)
                errors.Add($"File '{path}' có vẻ chứa thông tin bí mật ({secret}). Hãy gỡ trước khi tải lên.");

        var parameters = new List<SkillParameter>();
        if (files.TryGetValue(ParametersFile, out var parametersJson))
            parameters.AddRange(ParseParameters(parametersJson, errors));

        if (errors.Count > 0)
            return new SkillPackageResult(null, errors);

        var declared = parameters.Select(p => p.Key).ToHashSet();
        var used = files.Where(f => !f.Key.Equals(ParametersFile, StringComparison.Ordinal))
            .SelectMany(f => PlaceholderIn(f.Value)).Distinct().ToList();
        foreach (var key in used.Where(k => !declared.Contains(k)))
            warnings.Add($"Nội dung dùng {{{{{key}}}}} nhưng chưa khai báo trong {ParametersFile}.");

        return new SkillPackageResult(new ParsedSkill(
            meta.Name!, DisplayName(skillMd) ?? meta.Name!, meta.Description!, skillMd,
            files.Where(f => f.Key != SkillFile).ToDictionary(f => f.Key, f => f.Value, StringComparer.Ordinal),
            parameters, ChecksumOf(files), warnings), []);
    }

    public sealed record Frontmatter(string? Name, string? Description, string? Error);

    public static Frontmatter ParseFrontmatter(string skillMd)
    {
        var lines = skillMd.Replace("\r\n", "\n").Split('\n');
        if (lines.Length < 3 || lines[0].Trim() != "---")
            return new Frontmatter(null, null, "SKILL.md phải bắt đầu bằng khối frontmatter '---' có name và description.");
        var end = Array.FindIndex(lines, 1, l => l.Trim() == "---");
        if (end < 0)
            return new Frontmatter(null, null, "Frontmatter của SKILL.md thiếu dòng '---' đóng.");

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < end; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');
            if (colon <= 0 || char.IsWhiteSpace(line[0]))
                continue;
            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (value is ">" or "|" or ">-" or "|-")
            {
                var folded = value.StartsWith('>');
                var parts = new List<string>();
                while (i + 1 < end && (lines[i + 1].Length == 0 || char.IsWhiteSpace(lines[i + 1][0])))
                    parts.Add(lines[++i].Trim());
                value = string.Join(folded ? " " : "\n", parts.Where(p => p.Length > 0));
            }
            else if (value.Length >= 2 && (value[0] == '"' && value[^1] == '"' || value[0] == '\'' && value[^1] == '\''))
                value = value[1..^1];
            values[key] = value;
        }

        if (!values.TryGetValue("name", out var name) || !NamePattern().IsMatch(name))
            return new Frontmatter(null, null, "name trong frontmatter bắt buộc: chữ thường, số, gạch ngang, bắt đầu bằng chữ/số, tối đa 64 ký tự.");
        if (!values.TryGetValue("description", out var description) || string.IsNullOrWhiteSpace(description))
            return new Frontmatter(null, null, "description trong frontmatter bắt buộc (mô tả skill làm gì và khi nào dùng).");
        if (description.Length > MaxDescriptionLength)
            return new Frontmatter(null, null, $"description tối đa {MaxDescriptionLength} ký tự.");
        return new Frontmatter(name, description, null);
    }

    public static string? DisplayName(string skillMd)
    {
        var lines = skillMd.Replace("\r\n", "\n").Split('\n');
        var end = lines.Length > 0 && lines[0].Trim() == "---" ? Array.FindIndex(lines, 1, l => l.Trim() == "---") : -1;
        foreach (var line in lines.Skip(Math.Max(end + 1, 0)))
            if (line.StartsWith("# "))
            {
                var title = line[2..].Trim();
                return title.Length is > 0 and <= 200 ? title : null;
            }
        return null;
    }

    private static readonly IReadOnlySet<string> ParameterTypes = new HashSet<string> { "text", "number", "boolean" };

    private static List<SkillParameter> ParseParameters(string json, List<string> errors)
    {
        var result = new List<SkillParameter>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"{ParametersFile} phải là một mảng JSON.");
                return result;
            }
            if (doc.RootElement.GetArrayLength() > MaxParameters)
            {
                errors.Add($"{ParametersFile} tối đa {MaxParameters} tham số.");
                return result;
            }
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"Mỗi phần tử của {ParametersFile} phải là đối tượng.");
                    continue;
                }
                var key = item.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString()! : "";
                if (!KeyPattern().IsMatch(key))
                {
                    errors.Add($"{ParametersFile}: key '{key}' không hợp lệ (chữ thường, số, gạch dưới, bắt đầu bằng chữ, tối đa 40 ký tự).");
                    continue;
                }
                if (result.Any(p => p.Key == key))
                {
                    errors.Add($"{ParametersFile}: key '{key}' bị trùng.");
                    continue;
                }
                var type = item.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "text";
                if (!ParameterTypes.Contains(type))
                {
                    errors.Add($"{ParametersFile}: type '{type}' của '{key}' không hợp lệ (text, number, boolean).");
                    continue;
                }
                var label = item.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString()! : key;
                var def = item.TryGetProperty("default", out var d) && d.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
                    ? (d.ValueKind == JsonValueKind.String ? d.GetString() : d.GetRawText())
                    : null;
                var required = item.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
                result.Add(new SkillParameter(key, label, type, def, required));
            }
        }
        catch (JsonException)
        {
            errors.Add($"{ParametersFile} không phải JSON hợp lệ.");
        }
        return result;
    }

    public static bool IsSafePath(string? path, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(path) || path.Length > 200 || path.Any(char.IsControl))
            return false;
        var p = path.Replace('\\', '/');
        if (p.StartsWith('/') || p.Contains(':') || p.Contains("//"))
            return false;
        var segments = p.Split('/');
        if (segments.Any(s => s is "" or "." or ".." || s.Trim() != s))
            return false;
        normalized = string.Join('/', segments);
        return true;
    }

    private static Dictionary<string, string> StripCommonRoot(Dictionary<string, string> files)
    {
        if (files.Count == 0 || files.ContainsKey(SkillFile))
            return files;
        var roots = files.Keys.Select(k => k.Contains('/') ? k[..k.IndexOf('/')] : "").Distinct().ToList();
        if (roots.Count != 1 || roots[0].Length == 0)
            return files;
        var prefix = roots[0] + "/";
        return files.ToDictionary(f => f.Key[prefix.Length..], f => f.Value, StringComparer.Ordinal);
    }

    public static string ChecksumOf(IReadOnlyDictionary<string, string> files)
    {
        using var sha = SHA256.Create();
        var sb = new StringBuilder();
        foreach (var (path, content) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            sb.Append(path).Append('\0').Append(content).Append('\0');
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    public static IEnumerable<string> PlaceholderIn(string text)
        => Placeholder().Matches(text).Select(m => m.Groups[1].Value);

    public static string? FindSecret(string content)
    {
        foreach (var (name, pattern) in SecretPatterns)
            if (pattern.IsMatch(content))
                return name;
        return null;
    }

    private static readonly (string Name, Regex Pattern)[] SecretPatterns =
    [
        ("khoá riêng tư", new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----", RegexOptions.Compiled)),
        ("AWS access key", new Regex(@"\bAKIA[0-9A-Z]{16}\b", RegexOptions.Compiled)),
        ("API key Anthropic/OpenAI", new Regex(@"\bsk-(ant-)?[A-Za-z0-9_\-]{20,}", RegexOptions.Compiled)),
        ("GitHub token", new Regex(@"\bgh[pousr]_[A-Za-z0-9]{30,}\b", RegexOptions.Compiled)),
        ("Slack token", new Regex(@"\bxox[abprs]-[A-Za-z0-9-]{10,}", RegexOptions.Compiled)),
        ("JWT", new Regex(@"\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}", RegexOptions.Compiled)),
        ("mật khẩu gán trực tiếp", new Regex(@"(?i)\b(password|passwd|secret|api[_-]?key)\s*[:=]\s*['""]?[A-Za-z0-9/+_\-]{12,}", RegexOptions.Compiled)),
    ];

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    private static partial Regex NamePattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,39}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"\{\{\s*([a-z][a-z0-9_]{0,39})\s*\}\}")]
    private static partial Regex Placeholder();

    public static SkillDiff Diff(IReadOnlyDictionary<string, string> from, IReadOnlyDictionary<string, string> to)
        => new(
            to.Keys.Where(k => !from.ContainsKey(k)).Order(StringComparer.Ordinal).ToList(),
            from.Keys.Where(k => !to.ContainsKey(k)).Order(StringComparer.Ordinal).ToList(),
            to.Where(t => from.TryGetValue(t.Key, out var old) && old != t.Value).Select(t => t.Key).Order(StringComparer.Ordinal).ToList());
}

public sealed record SkillDiff(IReadOnlyList<string> Added, IReadOnlyList<string> Removed, IReadOnlyList<string> Modified)
{
    public bool IsEmpty => Added.Count + Removed.Count + Modified.Count == 0;
}
